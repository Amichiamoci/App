using System.Net.Http.Headers;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OAuth;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace Amichiamoci.App.Configuration;

public static class AuthenticationSetup
{
    /// <summary>Holds the provider's identity for the single redirect between its callback and our sign-in.</summary>
    public const string ExternalScheme = "External";

    /// <summary>Present only when the provider has verified that the user owns the address.</summary>
    public const string VerifiedEmailClaim = "verified_email";

    /// <summary>The Staff API ends its sessions 31 days after sign-in, regardless of activity.</summary>
    private const int StaffApiSessionDays = 31;

    public static CookieSecurePolicy CookiePolicy(IHostEnvironment environment) =>
        environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;

    public static void AddAppAuthentication(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        var securePolicy = CookiePolicy(environment);
        var days = Math.Clamp(configuration.GetValue("Authentication:CookieDays", 30), 1, StaffApiSessionDays);

        services.AddAuthorization();
        var authentication = services
            .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(options =>
            {
                options.Cookie.Name = "__Oltre-tutto-tutt-altro"; // Harmless Easter egg in cookie name
                options.Cookie.Path = "/";
                options.Cookie.SecurePolicy = securePolicy;
                options.Cookie.SameSite = SameSiteMode.Lax;
                options.ExpireTimeSpan = TimeSpan.FromDays(days);
                // Renewing the cookie would outlive the Staff API session it carries.
                options.SlidingExpiration = false;
                options.LoginPath = "/accedi";
                options.AccessDeniedPath = "/accedi";
            })
            .AddCookie(ExternalScheme, options =>
            {
                options.Cookie.Name = "__Amichiamoci-External";
                options.Cookie.SecurePolicy = securePolicy;
                options.Cookie.SameSite = SameSiteMode.Lax;
                options.ExpireTimeSpan = TimeSpan.FromMinutes(5);
            });

        if (Credentials(configuration, "Google") is var (googleId, googleSecret))
        {
            authentication.AddGoogleOpenId(googleId, googleSecret, securePolicy);
        }
        if (Credentials(configuration, "GitHub") is var (gitHubId, gitHubSecret))
        {
            authentication.AddVerifiedGitHub(gitHubId, gitHubSecret, securePolicy);
        }
        if (Credentials(configuration, "Facebook") is var (facebookId, facebookSecret))
        {
            authentication.AddFacebookLogin(facebookId, facebookSecret, securePolicy);
        }
    }

    private static (string Id, string Secret)? Credentials(IConfiguration configuration, string provider)
    {
        var section = configuration.GetSection($"Social:{provider}");
        return section["ClientId"] is { Length: > 0 } id && section["ClientSecret"] is { Length: > 0 } secret
            ? (id, secret)
            : null;
    }

    /// <summary>Signs in through OpenID Connect, which validates the signature, issuer, audience, expiry and nonce.</summary>
    private static void AddGoogleOpenId(
        this AuthenticationBuilder authentication,
        string id,
        string secret,
        CookieSecurePolicy securePolicy) =>
        authentication.AddOpenIdConnect("Google", "Google", options =>
        {
            options.SignInScheme = ExternalScheme;
            options.Authority = "https://accounts.google.com";
            options.ClientId = id;
            options.ClientSecret = secret;
            options.CallbackPath = "/signin-google";
            options.ResponseType = OpenIdConnectResponseType.Code;
            options.Scope.Clear();
            options.Scope.Add("openid");
            options.Scope.Add("email");
            options.MapInboundClaims = false;

            // Returning through a plain redirect lets the protocol cookies stay SameSite=Lax.
            options.ResponseMode = OpenIdConnectResponseMode.Query;
            options.NonceCookie.SameSite = SameSiteMode.Lax;
            options.NonceCookie.SecurePolicy = securePolicy;
            options.CorrelationCookie.SameSite = SameSiteMode.Lax;
            options.CorrelationCookie.SecurePolicy = securePolicy;

            options.Events.OnRemoteFailure = ReturnWithoutIdentity;
            options.Events.OnTokenValidated = context =>
            {
                var identity = (ClaimsIdentity)context.Principal!.Identity!;
                if (identity.FindFirst("email") is { } email
                    && bool.TryParse(identity.FindFirst("email_verified")?.Value, out var verified)
                    && verified)
                {
                    identity.AddClaim(new(VerifiedEmailClaim, email.Value));
                }
                return Task.CompletedTask;
            };
        });

    /// <summary>GitHub offers OAuth without an ID token, so the verified address comes from its email API.</summary>
    private static void AddVerifiedGitHub(
        this AuthenticationBuilder authentication,
        string id,
        string secret,
        CookieSecurePolicy securePolicy) =>
        authentication.AddGitHub(options =>
        {
            options.SignInScheme = ExternalScheme;
            options.ClientId = id;
            options.ClientSecret = secret;
            options.Scope.Add("user:email");
            options.CorrelationCookie.SameSite = SameSiteMode.Lax;
            options.CorrelationCookie.SecurePolicy = securePolicy;
            options.Events.OnRemoteFailure = ReturnWithoutIdentity;
            options.Events.OnCreatingTicket = async context =>
            {
                if (await PrimaryGitHubEmail(context) is { } email)
                {
                    context.Identity!.AddClaim(new(VerifiedEmailClaim, email));
                }
            };
        });

    /// <summary>
    /// Signs in through OAuth, because Facebook still describes its OpenID Connect flow for websites as a test.
    /// Facebook requires users to confirm their address and omits it when it has no valid one.
    /// </summary>
    private static void AddFacebookLogin(
        this AuthenticationBuilder authentication,
        string id,
        string secret,
        CookieSecurePolicy securePolicy) =>
        authentication.AddFacebook(options =>
        {
            options.SignInScheme = ExternalScheme;
            options.AppId = id;
            options.AppSecret = secret;
            options.Scope.Clear();
            options.Scope.Add("email");
            options.Fields.Clear();
            options.Fields.Add("email");
            // Ask again for the address if the user refused to share it before.
            options.AdditionalAuthorizationParameters["auth_type"] = "rerequest";
            options.CorrelationCookie.SameSite = SameSiteMode.Lax;
            options.CorrelationCookie.SecurePolicy = securePolicy;
            options.Events.OnRemoteFailure = ReturnWithoutIdentity;
            options.Events.OnCreatingTicket = context =>
            {
                if (context.User.TryGetProperty("email", out var email) && email.GetString() is { Length: > 0 } address)
                {
                    context.Identity!.AddClaim(new(VerifiedEmailClaim, address));
                }
                return Task.CompletedTask;
            };
        });

    private static async Task<string?> PrimaryGitHubEmail(OAuthCreatingTicketContext context)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://api.github.com/user/emails");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", context.AccessToken);
        request.Headers.Accept.Add(new("application/vnd.github+json"));
        using var response = await context.Backchannel.SendAsync(request, context.HttpContext.RequestAborted);
        response.EnsureSuccessStatusCode();
        var emails = await response.Content.ReadFromJsonAsync<GitHubEmail[]>(context.HttpContext.RequestAborted);
        return emails?.FirstOrDefault(email => email is { Primary: true, Verified: true })?.Email;
    }

    /// <summary>Lets the callback page explain a cancelled or failed login instead of raising an error.</summary>
    private static Task ReturnWithoutIdentity(RemoteFailureContext context)
    {
        context.Response.Redirect("/accesso-esterno/conferma");
        context.HandleResponse();
        return Task.CompletedTask;
    }

    private sealed record GitHubEmail(string Email, bool Primary, bool Verified);
}
