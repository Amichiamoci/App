using System.Net;
using System.Text;

namespace Amichiamoci.Tests.Security;

/// <summary>Credentials and personal data must not reach pages, caches, errors or logs where they do not belong.</summary>
public sealed class ConfidentialityTests : IDisposable
{
    private const string InternalDetail = "SQLSTATE in /var/www/private.php";

    private readonly FakeStaffApi staffApi = new();
    private readonly AppInstance app;
    private readonly Browser browser;

    public ConfidentialityTests() => browser = new(app = new(staffApi));

    public void Dispose()
    {
        app.Dispose();
        if (Directory.Exists(app.LogFolder))
        {
            Directory.Delete(app.LogFolder, recursive: true);
        }
    }

    private static readonly string[] Pages =
    [
        "/", "/in-evidenza", "/partite", "/partite?mine=true", "/classifiche", "/classifiche/tornei/5", "/parrocchie/12", "/eventi",
        "/eventi/2/partecipa", "/mappa", "/account", "/account/password", "/iscrizioni", "/iscrizioni/persona",
        "/iscrizioni/persona/101", "/iscrizioni/iscrivi/101", "/accedi", "/collegamento", "/crediti", "/inesistente"
    ];

    [Fact]
    public async Task PagesNeverContainCredentials()
    {
        await browser.Login(staffApi.Ada);
        foreach (var address in Pages)
        {
            var page = await browser.Open(address);
            var everything = WebUtility.HtmlDecode(page.Html) + page.Response.Headers;
            foreach (var secret in new[] { staffApi.Ada.Session!, staffApi.Ada.Password, FakeStaffApi.Token, "staff-api.invalid" })
            {
                Assert.False(everything.Contains(secret), $"{address} contains {secret}.");
                Assert.False(everything.Contains(Uri.EscapeDataString(secret)), $"{address} contains {secret}.");
            }
            // Only the first letters are enough to recognize a tax code.
            Assert.DoesNotContain("TSTTST0", everything);
        }
    }

    /// <summary>Otherwise the next person at a shared computer, or a proxy, could read the page again.</summary>
    [Fact]
    public async Task NoPageIsKeptByBrowsersOrProxies()
    {
        await browser.Login(staffApi.Ada);
        foreach (var address in Pages)
        {
            var page = await browser.Open(address);
            Assert.True(page.Response.Headers.CacheControl?.NoStore, $"{address} can be stored.");
        }
    }

    [Fact]
    public async Task EveryAnswerRestrictsWhatTheBrowserCanDo()
    {
        foreach (var address in new[] { "/", "/iscrizioni", "/inesistente", "/robots.txt" })
        {
            var headers = (await browser.Get(address)).Headers;
            string Header(string name) => string.Join(',', headers.GetValues(name));
            var policy = Header("Content-Security-Policy");
            Assert.Contains("default-src 'self'", policy);
            Assert.Contains("frame-ancestors 'none'", policy);
            Assert.DoesNotContain("unsafe-inline", policy.Split("script-src")[1].Split(';')[0]);
            Assert.Equal(("nosniff", "no-referrer"), (Header("X-Content-Type-Options"), Header("Referrer-Policy")));
            Assert.NotEmpty(Header("Strict-Transport-Security"));
        }
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.OK)]
    [InlineData(HttpStatusCode.BadRequest)]
    public async Task ErrorsHideTheirCause(HttpStatusCode status)
    {
        await browser.Login(staffApi.Ada);
        var form = await browser.Open("/iscrizioni/persona/101");
        foreach (var route in new[] { "my_data", "matches", "save_person", "login" })
        {
            staffApi.Failures[route] = (status, InternalDetail);
        }
        foreach (var page in new[] { await browser.Open("/iscrizioni"), await browser.Open("/partite"), await form.Submit("Salva anagrafica"), await browser.Login(staffApi.Bruno) })
        {
            Assert.DoesNotContain("SQLSTATE", page.Html);
            Assert.DoesNotContain("Exception", page.Html);
        }
        Assert.DoesNotContain("SQLSTATE", app.Log.Text);
    }

    [Fact]
    public async Task LogsContainNoPersonalData()
    {
        // A whole visit, with both successes and failures.
        await browser.Open("/partite?day=2026-06-20");
        await browser.Get("/signin-google?code=secret-code&state=secret-state");
        await (await browser.Open("/recupera-password")).Submit("Invia il collegamento", ("Indirizzo email", staffApi.Ada.Email));
        await browser.Post("/conferma-email", ("token", "secret-link"));
        await browser.Login(staffApi.Ada);
        var session = staffApi.Ada.Session!;
        var form = await browser.Open("/iscrizioni/persona/101");
        staffApi.Failures["save_person"] = (HttpStatusCode.BadGateway, InternalDetail);
        await form.Submit("Salva anagrafica", ("Documento di identità", new Attachment[] { new("Carta di Ada.pdf", "1") }));
        staffApi.Failures["my_data"] = (HttpStatusCode.InternalServerError, InternalDetail);
        await browser.Open("/iscrizioni");
        await browser.Open("/account");

        // The request log is written in the background about once per second.
        var requests = "";
        for (var attempt = 0; attempt < 50 && !requests.Contains("GET /account"); attempt++)
        {
            await Task.Delay(100);
            requests = string.Concat(Directory.GetFiles(app.LogFolder).Select(ReadShared));
        }
        // Both logs are useful for an investigation.
        Assert.Matches(@"203\.0\.113\.7.* POST /accedi 302", requests);
        Assert.Contains("GET /iscrizioni 503", requests);
        Assert.Contains("my_data failed with InternalServerError", app.Log.Text);

        string[] secrets =
        [
            .. staffApi.Ada.Secrets, staffApi.Ada.Password, session, Uri.EscapeDataString(session), FakeStaffApi.Token,
            "secret-code", "secret-state", "secret-link", "Carta di Ada", "2026-06-20", "SQLSTATE", "__Oltre"
        ];
        foreach (var secret in secrets)
        {
            Assert.DoesNotContain(secret, requests + app.Log.Text, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task OldRequestLogsAreRemoved()
    {
        Directory.CreateDirectory(app.LogFolder);
        for (var day = 1; day <= 5; day++)
        {
            // The files of the containers that this one replaced.
            var file = Path.Combine(app.LogFolder, $"requests-old{day}-2026010{day}.0000.txt");
            await File.WriteAllTextAsync(file, $"day {day}");
            File.SetLastWriteTimeUtc(file, new DateTime(2026, 1, day, 0, 0, 0, DateTimeKind.Utc));
        }
        app.Add("RequestLog:MaxFiles", "3");
        await browser.Get("/health/live");
        var files = string.Concat(Directory.GetFiles(app.LogFolder).Select(ReadShared));
        Assert.DoesNotContain("day 2", files);
        Assert.Contains("day 3", files);
        Assert.Contains("day 5", files);
    }

    private static string ReadShared(string path)
    {
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        return new StreamReader(file, Encoding.UTF8).ReadToEnd();
    }
}
