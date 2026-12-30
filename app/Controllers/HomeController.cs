using System.Net;
using Amichiamoci.App.Configuration;
using Amichiamoci.App.Models;
using Amichiamoci.App.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Sidio.Sitemap.AspNetCore;

namespace Amichiamoci.App.Controllers;

public sealed class HomeController(IApiClient api) : Controller
{
    [HttpGet("/")]
    [SitemapInclude]
    [PublicPage("Edizione in corso, partite in evidenza con i risultati e accesso alle iscrizioni.")]
    public async Task<IActionResult> Index(CancellationToken token)
    {
        var edition = api.Edition(token);
        var tournaments = api.Tournaments(token);
        var live = api.LiveMatches(token);
        var personal = PersonalMatchesToday(token);
        await Task.WhenAll(edition, tournaments, live, personal);

        var model = new HomePage(
            await edition,
            new(await live, await tournaments),
            await personal is { } matches ? new(matches, await tournaments) : null,
            this.CurrentUser is not null,
            SawBanner((await edition).Year));
        return View(model);
    }

    /// <summary>
    /// Tells whether this browser already saw the banner of this edition in the last day, and otherwise remembers it from now.
    /// A cookie lets the server choose the size of the banner, so it does not change while the page loads.
    /// </summary>
    private bool SawBanner(int? year)
    {
        const string cookie = "banner";
        var value = $"{year}";
        if (Request.Cookies[cookie] == value)
        {
            return true;
        }
        Response.Cookies.Append(cookie, value, new CookieOptions
        {
            MaxAge = TimeSpan.FromDays(1),
            HttpOnly = true,
            SameSite = SameSiteMode.Lax,
            Secure = Request.IsHttps
        });
        return false;
    }

    /// <summary>Keeps the public part of the page available when personal matches cannot be read.</summary>
    private async Task<Match[]?> PersonalMatchesToday(CancellationToken token)
    {
        if (this.CurrentUser is not { } user)
        {
            return null;
        }
        try
        {
            var filter = new MatchFilter(DateOnly.FromDateTime(DateTime.Today), null, null, null, Mine: true);
            return filter.Apply(await api.MyMatches(user.Session, token));
        }
        catch (ApiException error)
        {
            if (error.Status == HttpStatusCode.Forbidden)
            {
                await HttpContext.SignOutAsync();
            }
            return null;
        }
    }

    [HttpGet("/in-evidenza")]
    public async Task<IActionResult> Live(CancellationToken token)
    {
        var tournaments = api.Tournaments(token);
        var live = api.LiveMatches(token);
        await Task.WhenAll(tournaments, live);
        return PartialView("_LiveMatches", new MatchList(await live, await tournaments));
    }

    [HttpGet("/mappa")]
    [SitemapInclude]
    [PublicPage("Campi e luoghi di Amichiamoci, con indirizzi e indicazioni stradali.")]
    public async Task<IActionResult> Map(CancellationToken token) =>
        View((await api.Edition(token)).Fields);

    [HttpGet("/privacy")]
    public IActionResult Privacy([FromServices] IOptions<AppConfiguration> settings) =>
        Redirect(settings.Value.PrivacyUrl);

    [HttpGet("/crediti")]
    [SitemapInclude]
    [PublicPage("Autori dell’app, codice sorgente e licenze dei componenti usati.")]
    public IActionResult Credits() => View();

    [Route("/errore/{status:int?}")]
    [IgnoreAntiforgeryToken]
    public IActionResult Error(int? status) =>
        View(status ?? Response.StatusCode);
}
