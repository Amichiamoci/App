using System.Net;

namespace Amichiamoci.Tests.Security;

/// <summary>The sign-in cookie, which is the only place where the app remembers a user.</summary>
public sealed class SessionTests : IDisposable
{
    private readonly FakeStaffApi staffApi = new();
    private readonly AppInstance app;
    private readonly Browser browser;

    public SessionTests() => browser = new(app = new(staffApi));

    public void Dispose() => app.Dispose();

    private async Task<bool> SignedInOn(AppInstance instance)
    {
        browser.App = instance;
        return (await browser.Open("/account")).Text.Contains(staffApi.Ada.Email);
    }

    [Fact]
    public async Task AnyInstanceRecognizesTheUser()
    {
        using var second = new AppInstance(staffApi);
        // Even the form and its submission may reach different instances.
        var form = await browser.Open("/accedi");
        browser.App = second;
        await form.Submit("Accedi", ("Indirizzo email", staffApi.Ada.Email), ("Password", staffApi.Ada.Password));
        Assert.True(await SignedInOn(second));
        Assert.True(await SignedInOn(app));
    }

    [Fact]
    public async Task TheCookieIsProtected()
    {
        var token = (await browser.Open("/accedi")).Token;
        var response = await browser.PostWithoutToken("/accedi",
            ("Form.Email", staffApi.Ada.Email), ("Form.Password", staffApi.Ada.Password), (Page.TokenField, token));
        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"), value => value.StartsWith("__Oltre")).ToLowerInvariant();
        Assert.Contains("; secure", cookie);
        Assert.Contains("; httponly", cookie);
        Assert.Contains("; samesite=lax", cookie);
        // Without a domain, other sites of the organizers never receive it.
        Assert.DoesNotContain("domain=", cookie);
        var expires = DateTimeOffset.Parse(cookie.Split("expires=")[1].Split(';')[0]);
        Assert.InRange(expires, DateTimeOffset.UtcNow.AddDays(29.9), DateTimeOffset.UtcNow.AddDays(30.1));
    }

    [Fact]
    public async Task AnAlteredCookieIsIgnored()
    {
        await browser.Login(staffApi.Ada);
        var original = browser.Session!;
        foreach (var position in new[] { 0, original.Length / 2, original.Length - 3 })
        {
            var changed = original.ToCharArray();
            changed[position] = changed[position] == 'A' ? 'B' : 'A';
            browser.Session = new(changed);
            Assert.False(await SignedInOn(app));
        }
        browser.Session = original;
        Assert.True(await SignedInOn(app));
    }

    [Fact]
    public async Task SecretsCanBeReplacedWithoutEndingTheSessions()
    {
        const string newer = "a-newer-secret-placed-before-the-old-one";
        const string old = "test-secret-shared-by-the-instances-0001";
        using var rotated = new AppInstance(staffApi) { { "DataProtection:Secrets:0", newer }, { "DataProtection:Secrets:1", old } };
        using var replaced = new AppInstance(staffApi) { { "DataProtection:Secrets:0", newer } };
        await browser.Login(staffApi.Ada);
        Assert.True(await SignedInOn(rotated));
        Assert.False(await SignedInOn(replaced));

        // New cookies use the newest secret, so an instance that does not have it cannot read them.
        await browser.Login(staffApi.Ada);
        Assert.True(await SignedInOn(replaced));
        Assert.False(await SignedInOn(app));
    }

    /// <summary>A copy of the cookie must not work for longer than the session of the Staff API, which lasts 31 days.</summary>
    [Theory]
    [InlineData(29, true)]
    [InlineData(30.1, false)]
    public async Task TheCookieExpiresAlsoOnTheServer(double days, bool valid)
    {
        await browser.Login(staffApi.Ada);
        using var later = new AppInstance(staffApi) { ClockOffset = TimeSpan.FromDays(days) };
        var copy = new Browser(later) { Session = browser.Session };
        Assert.Equal(valid, (await copy.Open("/account")).Text.Contains(staffApi.Ada.Email));
    }

    [Theory]
    [InlineData("/iscrizioni")]
    [InlineData("/iscrizioni/persona/101")]
    [InlineData("/eventi/2/partecipa")]
    [InlineData("/partite?mine=true")]
    public async Task ARevokedSessionAsksForANewLogin(string address)
    {
        await browser.Login(staffApi.Ada);
        staffApi.Ada.Session = null;
        var page = await browser.Open(address);
        Assert.Equal("/accedi?returnUrl=" + Uri.EscapeDataString(address), page.Address);
        Assert.Null(browser.Session);
    }

    [Fact]
    public async Task ARevokedSessionLeavesTheHomePageAvailable()
    {
        await browser.Login(staffApi.Ada);
        staffApi.Ada.Session = null;
        Assert.Equal(HttpStatusCode.OK, (await browser.Open("/")).Status);
        Assert.Null(browser.Session);
    }

    [Fact]
    public async Task LogoutForgetsTheUser()
    {
        await browser.Login(staffApi.Ada);
        await (await browser.Open("/account")).Submit("Esci");
        Assert.Null(browser.Session);
        Assert.StartsWith("/accedi", (await browser.Open("/iscrizioni")).Address);
    }
}
