using System.Globalization;
using Amichiamoci.App.Configuration;
using Amichiamoci.App.Models;
using Amichiamoci.App.Services;
using Microsoft.Extensions.Options;
using Sidio.Sitemap.AspNetCore.Middleware;

var builder = WebApplication.CreateBuilder(args);
var services = builder.Services;

// Any instance can serve any request because the signed-in user travels in an encrypted cookie.
services.AddSharedDataProtection(builder.Configuration);
services.AddAppAuthentication(builder.Configuration, builder.Environment);

services.AddTrustedProxies(builder.Configuration);
services.AddAccountRateLimit();
services.AddItalianMvc(builder.Environment);

services.AddRequestLog();
services.AddStaffApiCache(builder.Configuration);
services.AddServiceClients();
services.AddUploadLimits();
services.AddScoped<RegistrationService>();
services.AddSitemap();
services.AddHealthChecks();

var app = builder.Build();

if (!app.Environment.IsDevelopment() && !app.Services.GetRequiredService<IOptions<RecaptchaConfiguration>>().Value.Enabled)
{
    app.Logger.LogWarning("Password login has no reCAPTCHA protection because its keys are not configured.");
}

// Resolve proxy headers before anything reads the client address or the request scheme.
app.UseForwardedHeaders();
app.UseRequestLog();

// Use the same locale for rendered pages and request model binding.
var italian = CultureInfo.GetCultureInfo("it-IT");
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new(italian),
    SupportedCultures = [italian],
    SupportedUICultures = [italian],
    RequestCultureProviders = []
});

app.UseExceptionHandler(new ExceptionHandlerOptions
{
    ExceptionHandlingPath = "/errore",
    // Search engines keep the previous sitemap when the Staff API is only temporarily unavailable.
    StatusCodeSelector = error => error is ApiException
        ? StatusCodes.Status503ServiceUnavailable
        : StatusCodes.Status500InternalServerError
});
app.UseStatusCodePagesWithReExecute("/errore/{0}");
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseSecurityHeaders();
app.UseSitemap();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapStaticAssets();

// Check the process separately from the Staff API so an upstream outage does not restart healthy containers.
app.MapHealthChecks("/health/live");
app.MapGet("/health/staff-api", async (IApiClient api, CancellationToken token) =>
{
    try
    {
        await api.Edition(token, fresh: true);
        return Results.Ok();
    }
    catch (ApiException)
    {
        return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
    }
});

await app.RunAsync();

// Expose the entry point to the integration test host.
public partial class Program;
