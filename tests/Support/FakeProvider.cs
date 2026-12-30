using System.Net;
using System.Security.Cryptography;
using AspNet.Security.OAuth.GitHub;
using Microsoft.AspNetCore.Authentication.Facebook;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace Amichiamoci.Tests.Support;

/// <summary>Plays the server side of Google, GitHub and Facebook for one user.</summary>
public sealed class FakeProvider : HttpMessageHandler
{
    public const string ClientId = "client-id";

    private readonly RsaSecurityKey key = new(RSA.Create(2048)) { KeyId = "test" };

    public bool EmailVerified { get; set; } = true;
    public string Audience { get; set; } = ClientId;

    /// <summary>Nonce from the authorization request, which the ID token must repeat.</summary>
    public string? Nonce { get; set; }

    /// <summary>Issues tokens that belong to a different authorization request.</summary>
    public bool OtherNonce { get; set; }

    public void Configure(IServiceCollection services)
    {
        services.Configure<GitHubAuthenticationOptions>("GitHub", options => options.BackchannelHttpHandler = this);
        services.Configure<FacebookOptions>("Facebook", options => options.BackchannelHttpHandler = this);
        services.Configure<OpenIdConnectOptions>("Google", options =>
        {
            options.BackchannelHttpHandler = this;
            options.Configuration = new OpenIdConnectConfiguration
            {
                Issuer = "https://accounts.google.com",
                AuthorizationEndpoint = "https://accounts.google.com/o/oauth2/v2/auth",
                TokenEndpoint = "https://oauth2.googleapis.com/token"
            };
            options.Configuration.SigningKeys.Add(key);
            options.TokenValidationParameters.IssuerSigningKey = key;
        });
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        // Facebook puts the token and a version in its addresses.
        var url = request.RequestUri!;
        var body = url.Host == "graph.facebook.com" ? FacebookReply(url) : url.AbsoluteUri switch
        {
            "https://oauth2.googleapis.com/token" =>
                $$"""{"access_token":"access","token_type":"Bearer","expires_in":300,"id_token":"{{IdToken()}}"}""",
            "https://github.com/login/oauth/access_token" => """{"access_token":"access","token_type":"bearer"}""",
            "https://api.github.com/user" => """{"id":7,"login":"ada","email":"public@example.invalid"}""",
            "https://api.github.com/user/emails" => $$"""
                [{"email":"other@example.invalid","primary":false,"verified":true},
                 {"email":"ada@example.invalid","primary":true,"verified":{{(EmailVerified ? "true" : "false")}}}]
                """,
            var other => throw new InvalidOperationException($"Unexpected request to {other}")
        };
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(body, null, "application/json")
        });
    }

    /// <summary>Facebook omits the address instead of marking it as unverified.</summary>
    private string FacebookReply(Uri url) => url.Segments[^1] switch
    {
        "access_token" => """{"access_token":"access","token_type":"bearer","expires_in":300}""",
        "me" => EmailVerified ? """{"id":"7","email":"ada@example.invalid"}""" : """{"id":"7"}""",
        var other => throw new InvalidOperationException($"Unexpected Facebook request to {other}")
    };

    private string IdToken() => new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
    {
        Issuer = "https://accounts.google.com",
        Audience = Audience,
        Expires = DateTime.UtcNow.AddMinutes(5),
        SigningCredentials = new(key, SecurityAlgorithms.RsaSha256),
        Claims = new Dictionary<string, object>
        {
            ["sub"] = "7",
            ["email"] = "ada@example.invalid",
            ["email_verified"] = EmailVerified,
            ["nonce"] = OtherNonce ? "another-nonce" : Nonce ?? ""
        }
    });
}
