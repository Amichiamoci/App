using System.Net;
using System.Threading.RateLimiting;
using Amichiamoci.App.Controllers;
using Amichiamoci.App.Services;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Sidio.Sitemap.AspNetCore;
using Sidio.Sitemap.AspNetCore.Middleware;
using Sidio.Sitemap.Core.Services;

namespace Amichiamoci.App.Configuration;

public static class WebSetup
{
    public const string AccountRateLimit = "account";

    /// <summary>Accepts the client address and scheme only from the listed proxy addresses or networks.</summary>
    public static void AddTrustedProxies(this IServiceCollection services, IConfiguration configuration) =>
        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            var proxies = (configuration["TrustedProxies"] ?? "")
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            foreach (var proxy in proxies)
            {
                if (proxy.Contains('/'))
                {
                    options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(proxy));
                }
                else
                {
                    options.KnownProxies.Add(IPAddress.Parse(proxy));
                }
            }
        });

    /// <summary>Limits submitted account forms per client address within each instance.</summary>
    public static void AddAccountRateLimit(this IServiceCollection services) =>
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(AccountRateLimit, context => HttpMethods.IsPost(context.Request.Method)
                ? RateLimitPartition.GetFixedWindowLimiter(
                    context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 20,
                        Window = TimeSpan.FromMinutes(5)
                    })
                : RateLimitPartition.GetNoLimiter("read"));
        });

    /// <summary>Adds MVC with Italian binding errors, antiforgery on every mutation and uncached responses.</summary>
    public static void AddItalianMvc(this IServiceCollection services, IHostEnvironment environment)
    {
        services.AddHttpContextAccessor();
        services.AddRazorComponents();
        services.AddAntiforgery(options => options.Cookie.SecurePolicy = AuthenticationSetup.CookiePolicy(environment));
        services.AddControllersWithViews(options =>
        {
            options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
            options.Filters.Add(new ResponseCacheAttribute { NoStore = true, Location = ResponseCacheLocation.None });
            options.Filters.Add<StaffApiExceptionFilter>();

            // Form models state every required field themselves, with their own message.
            options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;

            var messages = options.ModelBindingMessageProvider;
            messages.SetAttemptedValueIsInvalidAccessor((_, _) => "Valore non valido.");
            messages.SetNonPropertyAttemptedValueIsInvalidAccessor(_ => "Valore non valido.");
            messages.SetValueMustNotBeNullAccessor(_ => "Inserisci un valore.");
            messages.SetMissingBindRequiredValueAccessor(_ => "Inserisci un valore.");
            messages.SetValueMustBeANumberAccessor(_ => "Inserisci un numero.");
            messages.SetMissingKeyOrValueAccessor(() => "Inserisci un valore.");
            messages.SetMissingRequestBodyRequiredValueAccessor(() => "Completa il modulo.");
            messages.SetNonPropertyValueMustBeANumberAccessor(() => "Inserisci un numero.");
            messages.SetUnknownValueIsInvalidAccessor(_ => "Valore non valido.");
            messages.SetNonPropertyUnknownValueIsInvalidAccessor(() => "Valore non valido.");
            messages.SetValueIsInvalidAccessor(_ => "Valore non valido.");
        });
    }

    /// <summary>Generates /sitemap.xml from the actions marked with SitemapInclude and the pages of the current edition.</summary>
    public static void AddSitemap(this IServiceCollection services) =>
        services
            .AddHttpContextAccessor()
            .AddDefaultSitemapServices<HttpContextBaseUrlProvider>()
            .AddCustomSitemapNodeProvider<EditionSitemapNodes>()
            .AddSitemapMiddleware(options =>
            {
                // A new page stays out until someone includes it, because it may need a login.
                options.EndpointInclusionMode = EndpointInclusionMode.OptIn;
                options.AssemblyMarker = typeof(Program);
            });

    /// <summary>Restricts what the browser may load, embed or submit, for both static files and pages.</summary>
    public static void UseSecurityHeaders(this IApplicationBuilder app)
    {
        var contentPolicy = string.Join("; ",
            "default-src 'self'",
            "script-src 'self' https://www.google.com https://www.gstatic.com",
            "style-src 'self' 'unsafe-inline'",
            "img-src 'self' data: blob: https:",
            "connect-src 'self' https://www.google.com",
            "frame-src https://www.google.com https://recaptcha.google.com",
            "object-src 'none'",
            "base-uri 'self'",
            "frame-ancestors 'none'",
            // Browsers also apply this rule to the redirect that follows a submitted login form.
            "form-action 'self' https://accounts.google.com https://github.com https://www.facebook.com https://m.facebook.com");

        app.Use((context, next) =>
        {
            var headers = context.Response.Headers;
            headers.ContentSecurityPolicy = contentPolicy;
            headers.XContentTypeOptions = "nosniff";
            headers.XFrameOptions = "DENY";
            headers["Referrer-Policy"] = "no-referrer";
            return next();
        });
    }
}
