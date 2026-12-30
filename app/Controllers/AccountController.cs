using System.Security.Claims;
using Amichiamoci.App.Configuration;
using Amichiamoci.App.Models;
using Amichiamoci.App.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using Sidio.Sitemap.AspNetCore;

namespace Amichiamoci.App.Controllers;

/// <summary>
/// Sign-in and password pages. The Staff Panel stores the accounts, checks the passwords and sends the emails,
/// while this app authenticates with external providers and keeps the resulting session in a cookie.
/// </summary>
[EnableRateLimiting(WebSetup.AccountRateLimit)]
public sealed class AccountController(
    IApiClient api,
    RecaptchaVerifier captcha,
    IAuthenticationSchemeProvider schemes,
    IOptions<RecaptchaConfiguration> recaptcha,
    IOptions<AppConfiguration> settings
) : Controller
{
    private const string InvalidLink = "Collegamento scaduto o già utilizzato. Richiedine uno nuovo.";

    private string? ClientIp
    {
        get
        {
            var address = HttpContext.Connection.RemoteIpAddress;
            return (address is { IsIPv4MappedToIPv6: true } ? address.MapToIPv4() : address)?.ToString();
        }
    }

    /// <summary>The Staff Panel appends "/#register=…" or "/#recover=…" to this address in its emails.</summary>
    private string EmailLinkUrl => settings.Value.PublicAddress(Url.Action(nameof(EmailLink)));

    [HttpGet("/account")]
    [SitemapInclude]
    [PublicPage("Impostazioni dell’app, scelta del tema e istruzioni per installarla.")]
    public IActionResult Settings() => View(model: this.CurrentUser?.Email);

    // Password login

    [HttpGet("/accedi")]
    [SitemapInclude]
    [PublicPage("Accesso all’app per iscriversi e seguire le proprie squadre.")]
    public Task<IActionResult> Login(string? returnUrl) => LoginView(new() { ReturnUrl = returnUrl });

    [HttpPost("/accedi")]
    public async Task<IActionResult> Login([Bind(Prefix = "Form")] LoginForm form, CancellationToken token)
    {
        if (ModelState.IsValid && !await captcha.Verify(form.Captcha, token))
        {
            ModelState.AddModelError("", "Verifica di sicurezza non riuscita. Riprova tra poco.");
        }

        StaffApiLogin? login = null;
        var success = ModelState.IsValid && await Try(
            async () => login = await api.LoginWithPassword(form.Email!.Trim(), form.Password!, ClientIp, token),
            "Accesso non riuscito. Verifica le credenziali e la conferma dell’indirizzo email.");
        return success ? await SignIn(login!, form.ReturnUrl) : await LoginView(form);
    }

    [Authorize]
    [HttpPost("/esci")]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }

    // External login

    [HttpPost("/accesso-esterno")]
    public async Task<IActionResult> External(string provider, string? returnUrl)
    {
        if (!(await ExternalProviders()).Any(scheme => scheme.Name == provider))
        {
            return NotFound();
        }
        var properties = new AuthenticationProperties
        {
            RedirectUri = Url.Action(nameof(ExternalCallback), new { returnUrl })
        };
        return Challenge(properties, provider);
    }

    [HttpGet("/accesso-esterno/conferma")]
    public async Task<IActionResult> ExternalCallback(string? returnUrl, CancellationToken token)
    {
        var external = await HttpContext.AuthenticateAsync(AuthenticationSetup.ExternalScheme);
        await HttpContext.SignOutAsync(AuthenticationSetup.ExternalScheme);

        if (!external.Succeeded)
        {
            ModelState.AddModelError("", "Accesso esterno non riuscito. Riprova.");
        }
        else if (external.Principal.FindFirstValue(AuthenticationSetup.VerifiedEmailClaim) is not { } email)
        {
            ModelState.AddModelError("", "Il servizio scelto non ha fornito un indirizzo email valido e verificato.");
        }
        else
        {
            StaffApiLogin? login = null;
            if (await Try(
                async () => login = await api.LoginWithOpenId(email, ClientIp, token),
                "Accesso non consentito per questo indirizzo email."))
            {
                return await SignIn(login!, returnUrl);
            }
        }
        return await LoginView(new() { ReturnUrl = returnUrl });
    }

    // Registration

    [HttpGet("/crea-account")]
    [SitemapInclude]
    [PublicPage("Creazione di un account per iscrivere sé stessi e i propri familiari.")]
    public IActionResult Register() => View(new RegisterForm());

    [HttpPost("/crea-account")]
    public async Task<IActionResult> Register(RegisterForm form, CancellationToken token)
    {
        // The Staff API gives the same answer for a new and an existing address, so this message must too.
        return ModelState.IsValid && await Try(
            () => api.Register(form.Email!.Trim(), form.Password!, EmailLinkUrl, token),
            "Verifica l’indirizzo email e la password.")
            ? this.RedirectWithNotice(
                "Controlla la tua posta e apri il collegamento per confermare l’indirizzo email. Se hai già un account, accedi.",
                nameof(Login))
            : View(form);
    }

    // Links sent by email

    /// <summary>The token is in the URL fragment, which only the browser can read and submit.</summary>
    [HttpGet("/collegamento")]
    public IActionResult EmailLink() => View();

    [HttpPost("/conferma-email")]
    public async Task<IActionResult> Verify(string? token, CancellationToken cancellation)
    {
        StaffApiLogin? login = null;
        return !string.IsNullOrEmpty(token) && await Try(
            async () => login = await api.Verify(token, ClientIp, cancellation),
            InvalidLink)
            ? await SignIn(login!, returnUrl: null)
            : await LoginView(new());
    }

    // Forgotten password

    [HttpGet("/recupera-password")]
    [SitemapInclude]
    [PublicPage("Richiesta di una nuova password per il proprio account.")]
    public IActionResult Recover() => View(new EmailForm());

    [HttpPost("/recupera-password")]
    public async Task<IActionResult> Recover(EmailForm form, CancellationToken token)
    {
        return ModelState.IsValid && await Try(
            () => api.RecoverPassword(form.Email!.Trim(), EmailLinkUrl, token),
            "Verifica l’indirizzo email.")
            ? this.RedirectWithNotice(
                "Se l’indirizzo è associato a un account verificato, riceverai un messaggio. Controlla anche la posta indesiderata.",
                nameof(Login))
            : View(form);
    }

    [HttpPost("/nuova-password")]
    public async Task<IActionResult> Reset(ResetPasswordForm form, CancellationToken token)
    {
        if (!ModelState.IsValid || !await Try(
            () => api.ResetPassword(form.Token!, form.Password!, token),
            InvalidLink))
        {
            return View(form);
        }

        // A reset revokes every session, including one still open in this browser.
        await HttpContext.SignOutAsync();
        return this.RedirectWithNotice("Password aggiornata. Ora puoi accedere.", nameof(Login));
    }

    // Password change

    [Authorize]
    [HttpGet("/account/password")]
    public IActionResult ChangePassword() => View(new ChangePasswordForm());

    [Authorize]
    [HttpPost("/account/password")]
    public async Task<IActionResult> ChangePassword(ChangePasswordForm form, CancellationToken token)
    {
        if (!ModelState.IsValid || !await Try(
            () => api.ChangePassword(this.CurrentUser!.Email, form.OldPassword!, form.Password!, token),
            "La password attuale non è corretta."))
        {
            return View(form);
        }

        await HttpContext.SignOutAsync();
        return this.RedirectWithNotice("Password aggiornata. Accedi con la nuova password.", nameof(Login));
    }

    private async Task<IActionResult> SignIn(StaffApiLogin login, string? returnUrl)
    {
        var user = new SignedInUser(login.Email, login.Session);
        await HttpContext.SignInAsync(user.ToPrincipal(), new AuthenticationProperties { IsPersistent = true });
        return LocalRedirect(Url.IsLocalUrl(returnUrl) ? returnUrl! : "/");
    }

    /// <summary>Sends a request to the Staff API and reports a failure on the form without exposing the upstream message.</summary>
    private async Task<bool> Try(Func<Task> request, string rejection)
    {
        try
        {
            await request();
            return true;
        }
        catch (ApiException error)
        {
            ModelState.AddModelError("", error.Rejected
                ? rejection
                : "Servizio temporaneamente indisponibile. Riprova tra poco.");
            return false;
        }
    }

    /// <summary>Only the configured external providers have a display name.</summary>
    private async Task<AuthenticationScheme[]> ExternalProviders() =>
        [.. (await schemes.GetAllSchemesAsync()).Where(scheme => scheme.DisplayName is not null)];

    private async Task<IActionResult> LoginView(LoginForm form) =>
        View("Login", new LoginPage(form, recaptcha.Value.SiteKey, await ExternalProviders()));
}
