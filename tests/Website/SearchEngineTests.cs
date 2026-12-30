using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Amichiamoci.App.Configuration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Sidio.Sitemap.AspNetCore;

namespace Amichiamoci.Tests.Website;

/// <summary>What search engines and assistants can find.</summary>
public sealed class SearchEngineTests : IDisposable
{
    /// <summary>Address written in the static files, which do not follow the configuration.</summary>
    private const string Production = "https://app.amichiamoci.it";

    private readonly FakeStaffApi staffApi = new();
    private readonly AppInstance app;
    private readonly Browser browser;

    public SearchEngineTests() => browser = new(app = new(staffApi));

    public void Dispose() => app.Dispose();

    [Fact]
    public async Task SitemapListsOnlyPagesThatGuestsCanIndex()
    {
        var response = await browser.Get("/sitemap.xml");
        Assert.Equal("application/xml", response.Content.Headers.ContentType?.MediaType);
        var xml = XDocument.Parse(await response.Content.ReadAsStringAsync());
        XNamespace schema = "http://www.sitemaps.org/schemas/sitemap/0.9";
        Assert.Equal(schema + "urlset", xml.Root!.Name);
        var addresses = xml.Descendants(schema + "loc").Select(location => location.Value).ToArray();

        Assert.Equal(addresses.Distinct(), addresses);
        Assert.DoesNotContain(xml.Descendants(), element => element.IsEmpty);
        foreach (var path in new[] { "/", "/partite", "/classifiche", "/classifiche/tornei/5", "/parrocchie/12", "/eventi", "/mappa", "/accedi" })
        {
            Assert.Contains(Browser.Site + path, addresses);
        }
        foreach (var address in addresses)
        {
            Assert.StartsWith(Browser.Site, address);
            var page = (await browser.Open(address[Browser.Site.Length..])).Html;
            Assert.Contains($"<link rel=\"canonical\" href=\"{address}\"", page);
            Assert.Contains("<meta name=\"description\"", page);
            Assert.DoesNotContain("noindex", page);
        }
    }

    [Theory]
    [InlineData("/partite?day=2026-06-20", "/partite")]
    [InlineData("/classifica", "/classifiche")]
    [InlineData("/accedi?returnUrl=%2Fiscrizioni", "/accedi")]
    public async Task VariantsPointToTheMainPage(string path, string canonical) =>
        Assert.Contains($"<link rel=\"canonical\" href=\"{Browser.Site}{canonical}\"", (await browser.Open(path)).Html);

    [Theory]
    [InlineData("/collegamento")]
    [InlineData("/inesistente")]
    [InlineData("/parrocchie/99")]
    public async Task OtherPagesAreNotIndexed(string path)
    {
        var page = await (await browser.Get(path)).Content.ReadAsStringAsync();
        Assert.Contains("<meta name=\"robots\" content=\"noindex\"", page);
        Assert.DoesNotContain("canonical", page);
    }

    /// <summary>Fails when robots.txt, written by hand, no longer matches the pages that need a login.</summary>
    [Fact]
    public async Task RobotsAreKeptOutOfPrivatePagesOnly()
    {
        var response = await browser.Get("/robots.txt");
        Assert.Equal("text/plain; charset=utf-8", response.Content.Headers.ContentType?.ToString());
        var lines = (await response.Content.ReadAsStringAsync()).Split('\n', StringSplitOptions.TrimEntries);
        Assert.Contains("User-agent: *", lines);
        Assert.Contains("Allow: /", lines);
        Assert.Contains($"Sitemap: {Production}/sitemap.xml", lines);

        var blocked = lines
            .Where(line => line.StartsWith("Disallow: "))
            .Select(line => new Regex("^" + Regex.Escape(line["Disallow: ".Length..]).Replace("\\*", ".*")))
            .ToArray();
        var pages = app.Services.GetRequiredService<IActionDescriptorCollectionProvider>().ActionDescriptors.Items
            .Where(action => action.EndpointMetadata.OfType<HttpGetAttribute>().Any());
        foreach (var page in pages)
        {
            var path = "/" + Regex.Replace(page.AttributeRouteInfo!.Template!, @"\{[^}]*\}", "1");
            var personal = page.EndpointMetadata.OfType<IAuthorizeData>().Any();
            Assert.True(personal == blocked.Any(rule => rule.IsMatch(path)), $"Check {path} in robots.txt.");
        }
    }

    /// <summary>Fails when llms.txt, written by hand, no longer lists the same fixed pages as the sitemap.</summary>
    [Fact]
    public async Task AssistantsFindThePublicPages()
    {
        var response = await browser.Get("/llms.txt");
        Assert.Equal("text/plain; charset=utf-8", response.Content.Headers.ContentType?.ToString());
        var text = await response.Content.ReadAsStringAsync();
        Assert.StartsWith("# Amichiamoci", text);

        var listed = Regex.Matches(text, $@"\({Regex.Escape(Production)}(/[^)]*)\)").Select(link => link.Groups[1].Value);
        var sitemap = XDocument.Parse((await browser.Open("/sitemap.xml")).Html);
        var pages = sitemap.Descendants()
            .Where(element => element.Name.LocalName == "loc")
            .Select(location => location.Value[Browser.Site.Length..])
            .Where(path => !path.Any(char.IsDigit));
        Assert.Equal(pages.Append("/sitemap.xml").Order(), listed.Order());
    }

    [Fact]
    public async Task OutageDoesNotEmptyTheSitemap()
    {
        staffApi.Failures["tournaments"] = (HttpStatusCode.BadGateway, "");
        var response = await browser.Get("/sitemap.xml");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.NotEqual(true, response.Headers.CacheControl?.Public);
    }

    private static IEnumerable<Type> Pages => typeof(Program).Assembly.GetTypes().Where(type => type.IsSubclassOf(typeof(Controller)));

    /// <summary>The sitemap library silently ignores the controllers that derive from another class.</summary>
    [Fact]
    public void ControllersDeriveDirectlyFromTheFrameworkClass() =>
        Assert.All(Pages, controller => Assert.Equal(typeof(Controller), controller.BaseType));

    /// <summary>Fails when a page has only one of the two attributes.</summary>
    [Fact]
    public void PublicPagesAreInTheSitemap()
    {
        var actions = Pages.SelectMany(controller => controller.GetMethods()).ToArray();
        var described = actions.Where(action => action.IsDefined(typeof(PublicPageAttribute))).Select(action => action.Name);
        var included = actions.Where(action => action.IsDefined(typeof(SitemapIncludeAttribute))).Select(action => action.Name);
        // The app lists the pages of these two by itself, one for each tournament and parish.
        Assert.Equal(described.Order(), included.Concat(["Tournament", "Parish"]).Order());
    }

    /// <summary>Fails for a new page until its author decides whether search engines should index it.</summary>
    [Fact]
    public void EveryPageForGuestsIsPublicOrKnowinglyHidden()
    {
        var hidden =
            from controller in Pages
            where !controller.IsDefined(typeof(AuthorizeAttribute))
            from action in controller.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            where action.IsDefined(typeof(HttpGetAttribute))
                && !action.IsDefined(typeof(AuthorizeAttribute))
                && !action.IsDefined(typeof(PublicPageAttribute))
            orderby action.Name
            select action.Name;
        // The email link page, the return from an external login, the live fragment and the redirect to the privacy site.
        Assert.Equal(["EmailLink", "ExternalCallback", "Live", "Privacy"], hidden);
    }
}
