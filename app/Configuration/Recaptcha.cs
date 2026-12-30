namespace Amichiamoci.App.Configuration;

/// <summary>Google reCAPTCHA v3 settings for the password login form, which is checked only when both keys are set.</summary>
public sealed class RecaptchaConfiguration
{
    public string? SiteKey { get; set; }
    public string? SecretKey { get; set; }

    /// <summary>Host where the token must have been issued. Defaults to the host of the public address.</summary>
    public string? Hostname { get; set; }

    public double MinimumScore { get; set; } = .5;

    public bool Enabled => !string.IsNullOrWhiteSpace(SiteKey) && !string.IsNullOrWhiteSpace(SecretKey);

    /// <summary>A single key is a mistake that would otherwise leave the login unprotected.</summary>
    public bool Valid
        => string.IsNullOrWhiteSpace(SiteKey) == string.IsNullOrWhiteSpace(SecretKey)
        && MinimumScore is >= 0 and <= 1;
}
