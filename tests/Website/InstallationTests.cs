using System.Net;
using System.Text.Json;

namespace Amichiamoci.Tests.Website;

/// <summary>The files that let browsers and Android install the site as an app.</summary>
public sealed class InstallationTests : IDisposable
{
    private const string Package = "it.amichiamoci.app";
    private static readonly string Fingerprint = string.Join(':', Enumerable.Repeat("AB", 32));

    private readonly FakeStaffApi staffApi = new();
    private readonly AppInstance app;
    private readonly AppInstance android;
    private readonly Browser browser;

    public InstallationTests()
    {
        app = new(staffApi);
        android = new(staffApi)
        {
            { "Android:PackageName", Package },
            { "Android:CertificateFingerprints", $"{Fingerprint}, {Fingerprint}" }
        };
        browser = new(app);
    }

    public void Dispose()
    {
        app.Dispose();
        android.Dispose();
    }

    [Fact]
    public async Task ManifestShortcutsOpenPagesThatExist()
    {
        var response = await browser.Get("/manifest.webmanifest");
        Assert.Equal("application/manifest+json", response.Content.Headers.ContentType?.MediaType);
        var manifest = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal("Amichiamoci", manifest.GetProperty("short_name").GetString());
        Assert.Equal("standalone", manifest.GetProperty("display").GetString());
        Assert.False(manifest.TryGetProperty("related_applications", out _));

        await browser.Login(staffApi.Ada);
        var shortcuts = manifest.GetProperty("shortcuts").EnumerateArray().ToArray();
        Assert.Equal(4, shortcuts.Length);
        foreach (var shortcut in shortcuts)
        {
            Assert.InRange(shortcut.GetProperty("short_name").GetString()!.Length, 1, 12);
            var address = shortcut.GetProperty("url").GetString()!;
            var page = await browser.Open(address);
            Assert.Equal((HttpStatusCode.OK, address), (page.Status, page.Address));
        }
    }

    [Fact]
    public async Task AndroidAppIsDeclaredOnlyWhenConfigured()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await browser.Get("/.well-known/assetlinks.json")).StatusCode);
        Assert.Contains("data-android-app=\"\"", (await browser.Open("/")).Html);

        browser.App = android;
        Assert.Equal(
            $$$"""[{"relation":["delegate_permission/common.handle_all_urls"],"target":{"namespace":"android_app","package_name":"{{{Package}}}","sha256_cert_fingerprints":["{{{Fingerprint}}}","{{{Fingerprint}}}"]}}]""",
            (await browser.Open("/.well-known/assetlinks.json")).Html);
        Assert.Contains($$"""[{"platform":"play","id":"{{Package}}"}]""", (await browser.Open("/manifest.webmanifest")).Html);
        Assert.Contains($"data-android-app=\"{Package}\"", (await browser.Open("/accedi")).Html);
    }
}
