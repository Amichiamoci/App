using System.Net;

namespace Amichiamoci.Tests.Security;

/// <summary>Accounts and passwords, with the forms and the links received by email.</summary>
public sealed class SignInTests : IDisposable
{
    private readonly FakeStaffApi staffApi = new();
    private readonly AppInstance app;
    private readonly Browser browser;

    public SignInTests() => browser = new(app = new(staffApi));

    public void Dispose() => app.Dispose();

    [Fact]
    public async Task PasswordOpensThePageThatAskedForTheLogin()
    {
        var page = await browser.Open("/iscrizioni");
        Assert.Equal("/accedi?ReturnUrl=%2Fiscrizioni", page.Address);
        page = await page.Submit("Accedi", ("Indirizzo email", " ADA@example.invalid "), ("Password", staffApi.Ada.Password));
        Assert.Equal("/iscrizioni", page.Address);
        Assert.Contains("Ada Prova", page.Text);
        var fields = Assert.Single(staffApi.Requests, request => request.Route == "login").Fields;
        Assert.DoesNotContain("trusted_source", fields.Keys);
        Assert.Equal("203.0.113.7", fields["ipAddress"]);
    }

    /// <summary>The answer must not reveal which addresses have an account.</summary>
    [Fact]
    public async Task WrongPasswordAndUnknownAccountHaveTheSameAnswer()
    {
        async Task<Page> Try(string email) => await (await browser.Open("/accedi"))
            .Submit("Accedi", ("Indirizzo email", email), ("Password", "sbagliata"));
        var known = await Try(staffApi.Ada.Email);
        var unknown = await Try("nessuno@example.invalid");
        Assert.StartsWith("Accesso non riuscito.", Assert.Single(known.Errors));
        Assert.Equal((known.Status, known.Text), (unknown.Status, unknown.Text));
        Assert.Null(browser.Session);

        async Task<Page> Recover(string email) => await (await browser.Open("/recupera-password"))
            .Submit("Invia il collegamento", ("Indirizzo email", email));
        Assert.Equal((await Recover(staffApi.Ada.Email)).Notice, (await Recover("nessuno@example.invalid")).Notice);

        async Task<Page> Register(string email) => await (await browser.Open("/crea-account"))
            .Submit("Crea un account", ("Indirizzo email", email), ("Password", "una password"));
        Assert.Equal((await Register(staffApi.Ada.Email)).Notice, (await Register("nessuno@example.invalid")).Notice);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task OutagesAreNotBlamedOnThePassword(HttpStatusCode status)
    {
        staffApi.Failures["login"] = (status, "");
        var page = await browser.Login(staffApi.Ada);
        Assert.Equal(["Servizio temporaneamente indisponibile. Riprova tra poco."], page.Errors);
        Assert.Null(browser.Session);
        Assert.Equal(1, staffApi.Count("login"));
    }

    [Fact]
    public async Task ANewAccountWorksOnlyAfterTheEmailIsConfirmed()
    {
        var user = new FakeUser("eva@example.invalid", "una password");
        var page = await (await browser.Open("/crea-account"))
            .Submit("Crea un account", ("Indirizzo email", user.Email), ("Password", user.Password));
        Assert.StartsWith("Controlla la tua posta", page.Notice);
        // The address in the email comes from the configuration, never from the request.
        Assert.Equal(Browser.Site + "/collegamento", Assert.Single(staffApi.Changes).Fields["url_base"]);
        Assert.NotEmpty((await browser.Login(user)).Errors);
        Assert.Null(browser.Session);

        await browser.Post("/conferma-email", ("token", "invented"));
        Assert.Null(browser.Session);
        await browser.Post("/conferma-email", ("token", Assert.Single(staffApi.Links).Key));
        Assert.Contains(user.Email, (await browser.Open("/account")).Text);
    }

    [Fact]
    public async Task AForgottenPasswordIsReplacedThroughTheEmail()
    {
        // Another device is still signed in.
        var other = new Browser(app);
        await other.Login(staffApi.Ada);

        await (await browser.Open("/recupera-password")).Submit("Invia il collegamento", ("Indirizzo email", staffApi.Ada.Email));
        var link = Assert.Single(staffApi.Links).Key;
        var refused = await browser.Follow(await browser.Post("/nuova-password", ("Token", link), ("Password", "corta")), "/nuova-password");
        // The link survives a mistake.
        var page = await refused.Submit("Salva la nuova password", ("Nuova password", "password nuova"));
        Assert.Equal(("/accedi", "Password aggiornata. Ora puoi accedere."), (page.Address, page.Notice));
        Assert.Equal("password nuova", staffApi.Ada.Password);

        Assert.StartsWith("/accedi", (await other.Open("/iscrizioni")).Address);
        page = await browser.Follow(await browser.Post("/nuova-password", ("Token", link), ("Password", "password altrui")), "/nuova-password");
        Assert.Equal(["Collegamento scaduto o già utilizzato. Richiedine uno nuovo."], page.Errors);
        Assert.Equal("password nuova", staffApi.Ada.Password);
    }

    [Fact]
    public async Task ChangingThePasswordNeedsTheOldOneAndEndsTheSession()
    {
        await browser.Login(staffApi.Ada);
        var page = await (await browser.Open("/account/password"))
            .Submit("Cambia password", ("Password attuale", "sbagliata"), ("Nuova password", "password nuova"));
        Assert.Equal(["La password attuale non è corretta."], page.Errors);
        Assert.NotNull(browser.Session);

        page = await page.Submit("Cambia password", ("Password attuale", staffApi.Ada.Password), ("Nuova password", "password nuova"));
        Assert.Equal("/accedi", page.Address);
        Assert.Null(browser.Session);
        Assert.Equal("password nuova", staffApi.Ada.Password);
    }

    [Theory]
    [InlineData("corta")]
    [InlineData("èèèèèèèèèèèèèèèèèèèèèèèèèèèèèèèèèèèèè")] // 37 characters but 74 bytes
    public async Task NewPasswordsFollowTheLimitsOfTheStaffApi(string password)
    {
        var page = await (await browser.Open("/crea-account"))
            .Submit("Crea un account", ("Indirizzo email", "eva@example.invalid"), ("Password", password));
        Assert.Equal(["Scegli una password da 8 a 72 caratteri."], page.Errors);
        Assert.Empty(staffApi.Changes);
    }

    [Theory]
    [InlineData("https://evil.invalid/")]
    [InlineData("//evil.invalid/")]
    [InlineData("/\\evil.invalid/")]
    [InlineData("javascript:alert(1)")]
    public async Task LoginNeverLeadsToAnotherSite(string returnUrl)
    {
        Assert.Equal("/", (await browser.Login(staffApi.Ada, returnUrl)).Address);
        Assert.NotNull(browser.Session);
    }

    [Fact]
    public async Task ConfiguredCaptchaProtectsTheLogin()
    {
        Assert.DoesNotContain("recaptcha/api.js", (await browser.Open("/accedi")).Html);
        using var guarded = new AppInstance(staffApi) { { "Recaptcha:SiteKey", "site-key" }, { "Recaptcha:SecretKey", "secret-key" } };
        browser.App = guarded;
        var page = await browser.Open("/accedi");
        Assert.Contains("recaptcha/api.js?render=site-key", page.Html);
        Assert.DoesNotContain("secret-key", page.Html);
        // A form without the token is refused before Google or the Staff API are contacted.
        page = await browser.Login(staffApi.Ada);
        Assert.StartsWith("Verifica di sicurezza non riuscita.", Assert.Single(page.Errors));
        Assert.Empty(staffApi.Requests);
    }

    [Fact]
    public async Task RepeatedAttemptsAreStopped()
    {
        var page = await browser.Open("/accedi");
        for (var attempt = 0; attempt < 20; attempt++)
        {
            await page.Submit("Accedi", ("Indirizzo email", staffApi.Ada.Email), ("Password", "sbagliata"));
        }
        page = await page.Submit("Accedi", ("Password", staffApi.Ada.Password));
        Assert.Equal(HttpStatusCode.TooManyRequests, page.Status);
        Assert.Contains("Hai effettuato troppe richieste.", page.Text);
        Assert.Equal(20, staffApi.Count("login"));
        // Reading the pages stays possible.
        Assert.Equal(HttpStatusCode.OK, (await browser.Open("/accedi")).Status);
    }

    /// <summary>Otherwise a visitor could avoid the limit on the attempts, or sign in with the address of someone else.</summary>
    [Theory]
    [InlineData("", "203.0.113.7")]
    [InlineData("198.51.100.1", "203.0.113.7")]
    [InlineData("203.0.113.7", "192.0.2.99")]
    [InlineData("203.0.113.0/24", "192.0.2.99")]
    public async Task OnlyATrustedProxyDeclaresTheAddressOfTheVisitor(string trusted, string expected)
    {
        using var proxied = new AppInstance(staffApi) { { "TrustedProxies", trusted } };
        browser.App = proxied;
        var token = (await browser.Open("/accedi")).Token;
        var login = new HttpRequestMessage(HttpMethod.Post, "/accedi")
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["Form.Email"] = staffApi.Ada.Email,
                ["Form.Password"] = staffApi.Ada.Password,
                [Page.TokenField] = token
            })
        };
        login.Headers.Add("X-Forwarded-For", "192.0.2.99");
        await browser.Send(login);
        Assert.Equal(expected, staffApi.Requests[^1].Fields["ipAddress"]);
    }
}
