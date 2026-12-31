namespace Amichiamoci.App.Configuration;

/// <summary>Settings bound from the Application configuration section.</summary>
public sealed class AppConfiguration
{
    /// <summary>Staff API installation URL, including any prefix that precedes /api.</summary>
    public required string ApiBaseUrl { get; set; }

    public required string ApiToken { get; set; }

    /// <summary>HTTPS address of this app, for emailed links and search engines.</summary>
    public required string PublicBaseUrl { get; set; }

    public string PrivacyUrl { get; set; } = "https://www.amichiamoci.it/privacy";

    /// <summary>Attempts for read requests. Writes are always sent once.</summary>
    public int ReadAttempts { get; set; } = 2;

    public string VirtualFileSystem { get; set; } = "http://files:8080";

    /// <summary>Address of a page of this app as seen from the Internet.</summary>
    public string PublicAddress(string? path) => PublicBaseUrl.TrimEnd('/') + path;

    public bool Valid
        => IsServiceUrl(ApiBaseUrl)
        && !string.IsNullOrWhiteSpace(ApiToken)
        && ApiToken.All(c => c is >= '!' and <= '~')
        && IsServiceUrl(PublicBaseUrl)
        && new Uri(PublicBaseUrl).Scheme == Uri.UriSchemeHttps
        && IsWebUrl(PrivacyUrl)
        && IsServiceUrl(VirtualFileSystem)
        && ReadAttempts is >= 1 and <= 3;

    private static bool IsWebUrl(string? url)
        => Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && uri.Scheme is "http" or "https"
        && uri.UserInfo.Length == 0;

    /// <summary>Accepts a base URL to which a route can be appended.</summary>
    private static bool IsServiceUrl(string? url)
        => IsWebUrl(url)
        && new Uri(url!) is { Query: "", Fragment: "" };
}
