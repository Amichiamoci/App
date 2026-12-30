using System.Net;
using Amichiamoci.App.Configuration;
using Amichiamoci.App.Services;
using Microsoft.Extensions.Options;

namespace Amichiamoci.Tests.Services;

public class RecaptchaVerifierTests
{
    private static RecaptchaVerifier Verifier(Func<HttpRequestMessage, HttpResponseMessage> google, bool configured = true) => new(
        new StubHandler(google).Client(),
        Options.Create(configured ? new RecaptchaConfiguration { SiteKey = "site", SecretKey = "secret" } : new()),
        Options.Create(new AppConfiguration
        {
            ApiBaseUrl = FakeStaffApi.Url,
            ApiToken = FakeStaffApi.Token,
            PublicBaseUrl = "https://app.invalid"
        }));

    [Theory]
    [InlineData(true, .9, "login", "app.invalid", 0, true)]
    [InlineData(true, .5, "login", "app.invalid", 0, true)]
    [InlineData(false, .9, "login", "app.invalid", 0, false)]
    [InlineData(true, .4, "login", "app.invalid", 0, false)]
    [InlineData(true, .9, "other", "app.invalid", 0, false)]
    [InlineData(true, .9, "login", "evil.invalid", 0, false)]
    [InlineData(true, .9, "login", "app.invalid", 3, false)]
    public async Task OnlyAFreshMatchingTokenIsAccepted(
        bool success, double score, string action, string host, int ageMinutes, bool accepted)
    {
        var verifier = Verifier(_ => new(HttpStatusCode.OK)
        {
            Content = new StringContent(FormattableString.Invariant($$"""
                {"success":{{(success ? "true" : "false")}},"score":{{score}},"action":"{{action}}","hostname":"{{host}}",
                 "challenge_ts":"{{DateTime.UtcNow.AddMinutes(-ageMinutes):yyyy-MM-ddTHH:mm:ssZ}}"}
                """))
        });
        Assert.Equal(accepted, await verifier.Verify("token", default));
    }

    [Theory]
    [InlineData("")]
    [InlineData("<html></html>")]
    [InlineData("""{"success":false,"error-codes":["timeout-or-duplicate"]}""")]
    public async Task UnusableAnswersRefuseTheLogin(string body) =>
        Assert.False(await Verifier(_ => new(HttpStatusCode.OK) { Content = new StringContent(body) }).Verify("token", default));

    [Fact]
    public async Task OutagesRefuseTheLogin()
    {
        Assert.False(await Verifier(_ => throw new HttpRequestException()).Verify("token", default));
        Assert.False(await Verifier(_ => new(HttpStatusCode.TooManyRequests)).Verify("token", default));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task GoogleIsNotAskedWithoutATokenOrKeys(bool configured, bool accepted)
    {
        var verifier = Verifier(_ => throw new InvalidOperationException("Google must not be called."), configured);
        Assert.Equal(accepted, await verifier.Verify(null, default));
    }
}
