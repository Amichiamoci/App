namespace Amichiamoci.App.Configuration;

/// <summary>
/// Marks a page that anyone can read and that search engines should index.
/// The page's own metadata comes from this attribute, while SitemapInclude lists the page in the sitemap.
/// Pages without it ask search engines to ignore them.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class PublicPageAttribute(string description) : Attribute
{
    public string Description => description;
}
