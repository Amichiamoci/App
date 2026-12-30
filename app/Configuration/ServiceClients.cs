using Amichiamoci.App.Services;
using Microsoft.Extensions.Options;

namespace Amichiamoci.App.Configuration;

public static class ServiceClientSetup
{
    /// <summary>Registers validated settings and the typed clients for the Staff API, VirtualFS and reCAPTCHA.</summary>
    public static void AddServiceClients(this IServiceCollection services)
    {
        services
            .AddOptions<AppConfiguration>()
            .BindConfiguration("Application")
            .Validate(options => options.Valid, "Check the application URLs, API token and retry settings.")
            .ValidateOnStart();
        services
            .AddOptions<RecaptchaConfiguration>()
            .BindConfiguration("Recaptcha")
            .Validate(options => options.Valid, "Set both reCAPTCHA keys or neither, and a minimum score from 0 to 1.")
            .ValidateOnStart();

        services
            .AddOptions<AndroidConfiguration>()
            .BindConfiguration("Android")
            .Validate(options => options.Valid, "Set the Android package name together with its SHA-256 certificate fingerprints.")
            .ValidateOnStart();

        services
            .AddOptions<SocialLinksConfiguration>()
            .BindConfiguration("SocialLinks")
            .Validate(options => options.Valid, "Set each social link to a complete HTTPS address, or leave it out.")
            .ValidateOnStart();

        // Client loggers would record the Staff API session, which personal reads carry in the query string.
        services
            .AddHttpClient<IApiClient, ApiClient>((provider, http) =>
            {
                http.BaseAddress = BaseAddress(Settings(provider).ApiBaseUrl);
                // Registration and recovery wait while the Staff Panel delivers the email.
                http.Timeout = TimeSpan.FromSeconds(12);
                http.MaxResponseContentBufferSize = 4_000_000;
            })
            .ConfigurePrimaryHttpMessageHandler(WithoutRedirects)
            .RemoveAllLoggers();

        services
            .AddHttpClient<IVirtualFilesystem, VirtualFilesystemClient>((provider, http) =>
            {
                http.BaseAddress = BaseAddress(Settings(provider).VirtualFileSystem);
                // VirtualFS may convert several photos and try a second permitted backend before it answers.
                http.Timeout = TimeSpan.FromSeconds(60);
                http.MaxResponseContentBufferSize = 4096;
            })
            .ConfigurePrimaryHttpMessageHandler(WithoutRedirects)
            .RemoveAllLoggers();

        services
            .AddHttpClient<RecaptchaVerifier>(http =>
            {
                http.BaseAddress = new Uri("https://www.google.com/recaptcha/api/");
                http.Timeout = TimeSpan.FromSeconds(6);
            })
            .RemoveAllLoggers();
    }

    private static AppConfiguration Settings(IServiceProvider provider) =>
        provider.GetRequiredService<IOptions<AppConfiguration>>().Value;

    private static Uri BaseAddress(string url) => new(url.TrimEnd('/') + "/");

    /// <summary>Keeps credentials on the configured host even if it answers with a redirect.</summary>
    private static HttpClientHandler WithoutRedirects() => new()
    {
        AllowAutoRedirect = false,
        UseCookies = false
    };
}
