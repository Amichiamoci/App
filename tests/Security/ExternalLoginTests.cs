using Microsoft.AspNetCore.WebUtilities;

namespace Amichiamoci.Tests.Security;

public sealed class ExternalLoginTests : IDisposable
{
    private readonly FakeStaffApi staffApi = new();
    private readonly FakeProvider provider = new();
    private readonly AppInstance first;
    private readonly AppInstance second;
    private readonly Browser browser;

    public ExternalLoginTests()
    {
        first = new(staffApi) { Provider = provider };
        second = new(staffApi) { Provider = provider };
        browser = new(first);
    }

    public void Dispose()
    {
        first.Dispose();
        second.Dispose();
    }

    [Theory]
    [InlineData("Google")]
    [InlineData("GitHub")]
    [InlineData("Facebook")]
    public async Task AVerifiedAddressSignsInWithoutAPassword(string name)
    {
        var page = await SignIn(name);
        Assert.Equal("/iscrizioni", page.Address);
        Assert.Contains("Ada Prova", page.Text);
        var fields = Assert.Single(staffApi.Requests, request => request.Route == "login").Fields;
        Assert.Equal(("ada@example.invalid", "OpenID"), (fields["email"], fields["trusted_source"]));
        Assert.DoesNotContain("password", fields.Keys);
    }

    /// <summary>Otherwise anyone could enter the account of another person by declaring their address.</summary>
    [Theory]
    [InlineData("Google")]
    [InlineData("GitHub")]
    [InlineData("Facebook")]
    public async Task AnUnverifiedAddressIsRefused(string name)
    {
        provider.EmailVerified = false;
        await AssertRefused(await SignIn(name), "Il servizio scelto non ha fornito un indirizzo email valido e verificato.");
    }

    [Fact]
    public async Task ATokenIssuedToAnotherApplicationIsRefused()
    {
        provider.Audience = "another-client";
        await AssertRefused(await SignIn("Google"), "Accesso esterno non riuscito. Riprova.");
    }

    [Fact]
    public async Task ATokenIssuedForAnotherLoginIsRefused()
    {
        provider.OtherNonce = true;
        await AssertRefused(await SignIn("Google"), "Accesso esterno non riuscito. Riprova.");
    }

    /// <summary>An attacker could send their own callback address to a victim.</summary>
    [Fact]
    public async Task ACallbackStartedByAnotherBrowserIsRefused()
    {
        var callback = await Authorize("Google");
        var victim = new Browser(first);
        await AssertRefused(await victim.Open(callback), "Accesso esterno non riuscito. Riprova.");
        Assert.Null(victim.Session);
    }

    /// <summary>The browser could invent the fields that only the app may send.</summary>
    [Fact]
    public async Task ThePasswordFormCannotClaimAVerifiedAddress()
    {
        await browser.Post("/accedi",
            ("Form.Email", "ada@example.invalid"), ("Form.Password", "sbagliata"),
            ("trusted_source", "OpenID"), ("Form.TrustedSource", "OpenID"));
        Assert.Null(browser.Session);
        Assert.DoesNotContain("trusted_source", staffApi.Requests[^1].Fields.Keys);
    }

    [Fact]
    public async Task OnlyConfiguredServicesAreOffered()
    {
        using var plain = new AppInstance(staffApi);
        browser.App = plain;
        Assert.DoesNotContain("Accedi con", (await browser.Open("/accedi")).Text);
        var response = await browser.Post("/accesso-esterno", ("provider", "Google"));
        Assert.Equal(System.Net.HttpStatusCode.NotFound, response.StatusCode);
    }

    private Task AssertRefused(Page page, string message)
    {
        Assert.Equal([message], page.Errors);
        Assert.Null(browser.Session);
        Assert.Empty(staffApi.Requests);
        return Task.CompletedTask;
    }

    /// <summary>Starts on the first instance and returns from the provider to the second.</summary>
    private async Task<Page> SignIn(string name)
    {
        var callback = await Authorize(name);
        browser.App = second;
        return await browser.Open(callback);
    }

    /// <summary>Presses the button of the provider and returns the address where it would send the browser back.</summary>
    private async Task<string> Authorize(string name)
    {
        var page = await (await browser.Open("/accedi?returnUrl=%2Fiscrizioni")).Submit($"Accedi con {name}");
        var query = QueryHelpers.ParseQuery(new Uri(page.Address).Query);
        var callback = $"/signin-{name.ToLowerInvariant()}";
        Assert.Equal(Browser.Site + callback, query["redirect_uri"]);
        provider.Nonce = query.TryGetValue("nonce", out var nonce) ? nonce : default(string);
        return QueryHelpers.AddQueryString(callback, new Dictionary<string, string?> { ["code"] = "code", ["state"] = query["state"] });
    }
}
