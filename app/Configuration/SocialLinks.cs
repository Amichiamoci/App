namespace Amichiamoci.App.Configuration;

/// <summary>Addresses of the Amichiamoci social accounts, shown in the footer only when configured.</summary>
public sealed class SocialLinksConfiguration
{
    public string? Instagram { get; set; }

    public string? WhatsApp { get; set; }

    public string? TikTok { get; set; }

    public string? Facebook { get; set; }

    public string? YouTube { get; set; }

    /// <summary>The configured accounts, in the order of the footer.</summary>
    public IEnumerable<SocialLink> Links =>
        new SocialLink[]
        {
            new("Seguici su Instagram", "ti-brand-instagram", Instagram),
            new("Iscriviti al canale WhatsApp", "ti-brand-whatsapp", WhatsApp),
            new("Seguici su TikTok", "ti-brand-tiktok", TikTok),
            new("Seguici su Facebook", "ti-brand-facebook", Facebook),
            new("Iscriviti al canale YouTube", "ti-brand-youtube", YouTube)
        }
        .Where(link => !string.IsNullOrWhiteSpace(link.Url));

    public bool Valid => Links.All(link =>
        Uri.TryCreate(link.Url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps);
}

public sealed record SocialLink(string Label, string Icon, string? Url);
