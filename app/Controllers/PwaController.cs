using System.Text.Json;
using System.Text.Json.Serialization;
using Amichiamoci.App.Configuration;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Amichiamoci.App.Controllers;

/// <summary>Files that let browsers and Android install the site as an app.</summary>
[ResponseCache(Duration = 3600)]
public sealed class PwaController(IOptions<AndroidConfiguration> android) : ControllerBase
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    [HttpGet("/manifest.webmanifest")]
    public IActionResult Manifest() => new JsonResult(new
    {
        Id = "/",
        Name = "Amichiamoci App",
        ShortName = "Amichiamoci",
        Description = "Partite, classifiche e iscrizioni della manifestazione Amichiamoci.",
        Lang = "it-IT",
        StartUrl = "/",
        Scope = "/",
        Display = "standalone",
        ThemeColor = "#f5f7fb",
        BackgroundColor = "#f5f7fb",
        Categories = new[] { "sports", "entertainment" },
        Icons = new[]
        {
            Icon("/assets/brand/amichiamoci-192x192.png", 192),
            Icon("/assets/brand/amichiamoci-512x512.png", 512),
            Icon("/assets/brand/amichiamoci-maskable-192x192.png", 192, "maskable"),
            Icon("/assets/brand/amichiamoci-maskable-512x512.png", 512, "maskable")
        },
        // Android shows four shortcuts at most and shortens names over 12 characters.
        Shortcuts = new[]
        {
            Shortcut("Le tue partite", "Le mie gare", Url.Action("Matches", "Competition", new { mine = true })),
            Shortcut("Classifiche", "Classifiche", Url.Action("Rankings", "Competition")),
            Shortcut("Iscrizione", "Iscrizione", Url.Action("Index", "Registration")),
            Shortcut("Eventi", "Eventi", Url.Action("Index", "Events"))
        },
        // Lets the browser recognize that the Android app is already installed.
        RelatedApplications = android.Value.Enabled
            ? new[] { new { Platform = "play", Id = android.Value.PackageName } }
            : null
    }, Json)
    {
        ContentType = "application/manifest+json"
    };

    /// <summary>Confirms to Android that the app belongs to this site, which removes the address bar.</summary>
    [HttpGet("/.well-known/assetlinks.json")]
    public IActionResult AssetLinks() => android.Value.Enabled
        ? new JsonResult(new[]
        {
            new
            {
                Relation = new[] { "delegate_permission/common.handle_all_urls" },
                Target = new
                {
                    Namespace = "android_app",
                    android.Value.PackageName,
                    Sha256CertFingerprints = android.Value.Fingerprints
                }
            }
        }, Json)
        : NotFound();

    private static object Icon(string path, int size, string purpose = "any") =>
        new { 
            Src = path, 
            Sizes = $"{size}x{size}", 
            Type = "image/png", 
            Purpose = purpose 
        };

    private static object Shortcut(string name, string shortName, string? url) =>
        new { 
            Name = name, 
            ShortName = shortName, 
            Url = url, 
            Icons = new[] { Icon("/assets/brand/amichiamoci-192x192.png", 192) } 
        };
}
