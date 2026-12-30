namespace Amichiamoci.Tests.Services;

/// <summary>A wrong setting must stop the container at startup, instead of causing errors during the event.</summary>
public class ConfigurationTests
{
    private static readonly string Fingerprint = string.Join(':', Enumerable.Repeat("AB", 32));

    private static void Start(string[] settings)
    {
        using var app = new AppInstance(new());
        foreach (var setting in settings)
        {
            var (name, value) = (setting.Split('=', 2)[0], setting.Split('=', 2)[1]);
            app.Add(name, value.Replace("{fingerprint}", Fingerprint));
        }
        _ = app.Services;
    }

    [Theory]
    [InlineData("Application:ApiBaseUrl=")]
    [InlineData("Application:ApiBaseUrl=ftp://staff-api")]
    [InlineData("Application:ApiBaseUrl=https://staff-api/path?key=a")]
    [InlineData("Application:ApiToken=")]
    [InlineData("Application:ApiToken=with spaces")]
    [InlineData("Application:PublicBaseUrl=http://app.invalid")]
    [InlineData("Application:PublicBaseUrl=https://app.invalid/#x")]
    [InlineData("Application:PrivacyUrl=javascript:alert(1)")]
    [InlineData("Application:PrivacyUrl=/privacy")]
    [InlineData("Application:ReadAttempts=0")]
    [InlineData("DataProtection:Secrets:0=too-short")]
    [InlineData("DataProtection:Secrets:1=too-short")]
    [InlineData("Recaptcha:SiteKey=site")]
    [InlineData("Recaptcha:SecretKey=secret")]
    [InlineData("SocialLinks:Instagram=example.invalid/profilo")]
    [InlineData("SocialLinks:Instagram=javascript:alert(1)")]
    [InlineData("Uploads:MaxFileMegabytes=0")]
    [InlineData("Uploads:MaxFileMegabytes=48")]
    [InlineData("Cache:InfoSeconds=0")]
    [InlineData("Cache:InfoSeconds=90000")]
    [InlineData("Cache:ResultsSeconds=7200")]
    [InlineData("Android:PackageName=it.amichiamoci.app")]
    [InlineData("Android:PackageName=it.amichiamoci.app", "Android:CertificateFingerprints=ab:cd")]
    [InlineData("Android:PackageName=amichiamoci", "Android:CertificateFingerprints={fingerprint}")]
    [InlineData("Android:CertificateFingerprints={fingerprint}")]
    public void WrongSettingsStopTheApp(params string[] settings) => Assert.ThrowsAny<Exception>(() => Start(settings));

    [Theory]
    [InlineData("Application:ApiBaseUrl=http://staff-panel")]
    [InlineData("Recaptcha:SiteKey=", "Recaptcha:SecretKey=")]
    [InlineData("Recaptcha:SiteKey=site", "Recaptcha:SecretKey=secret")]
    [InlineData("SocialLinks:Instagram=")]
    [InlineData("Android:PackageName=", "Android:CertificateFingerprints=")]
    [InlineData("Android:PackageName=it.amichiamoci.app", "Android:CertificateFingerprints={fingerprint}, {fingerprint}")]
    [InlineData("Uploads:MaxFileMegabytes=5", "Uploads:MaxRequestMegabytes=100")]
    public void ValidSettingsStartTheApp(params string[] settings) => Start(settings);
}
