using System.Text.RegularExpressions;

namespace Amichiamoci.App.Configuration;

/// <summary>Identity of the Android app (Trusted Web Activity) that shows this site without browser controls.</summary>
public sealed partial class AndroidConfiguration
{
    public string? PackageName { get; set; }

    /// <summary>Comma-separated SHA-256 fingerprints of the certificates that sign the app.</summary>
    public string? CertificateFingerprints { get; set; }

    public bool Enabled => !string.IsNullOrWhiteSpace(PackageName);

    public string[] Fingerprints => (CertificateFingerprints ?? "")
        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    /// <summary>Android ignores a malformed declaration without reporting it, so both values are checked at startup.</summary>
    public bool Valid => Enabled
        ? Package().IsMatch(PackageName!) && Fingerprints.Length > 0 && Fingerprints.All(value => Fingerprint().IsMatch(value))
        : Fingerprints.Length == 0;

    [GeneratedRegex(@"\A[A-Za-z]\w*(\.[A-Za-z]\w*)+\z", RegexOptions.ECMAScript)]
    private static partial Regex Package();

    [GeneratedRegex(@"\A[0-9A-F]{2}(:[0-9A-F]{2}){31}\z")]
    private static partial Regex Fingerprint();
}
