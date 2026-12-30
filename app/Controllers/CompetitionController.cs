using Amichiamoci.App.Configuration;
using Amichiamoci.App.Models;
using Amichiamoci.App.Services;
using Microsoft.AspNetCore.Mvc;
using Sidio.Sitemap.AspNetCore;

namespace Amichiamoci.App.Controllers;

/// <summary>Fixtures, standings, tournaments and parishes.</summary>
public sealed class CompetitionController(IApiClient api) : Controller
{
    [HttpGet("/partite")]
    [SitemapInclude]
    [PublicPage("Calendario e risultati di tutte le partite, da filtrare per giorno, torneo, squadra e parrocchia.")]
    public async Task<IActionResult> Matches([FromQuery] MatchFilter filter, CancellationToken token)
    {
        if (filter.Mine && this.CurrentUser is null)
        {
            return Challenge();
        }

        var edition = api.Edition(token);
        var tournaments = api.Tournaments(token);
        var matches = LoadMatches(filter, token);
        var teams = filter.Mine
            ? api.MyTeams(this.CurrentUser!.Session, token)
            : Task.FromResult<TeamEntry[]>([]);
        await Task.WhenAll(edition, tournaments, matches, teams);

        var list = new MatchList(filter.Apply(await matches), await tournaments);
        return View(new MatchesPage(await edition, filter, list, await teams, DateOnly.FromDateTime(DateTime.Today)));
    }

    /// <summary>Asks the Staff API for the narrowest list that contains every match allowed by the filter.</summary>
    private Task<Match[]> LoadMatches(MatchFilter filter, CancellationToken token)
    {
        if (filter.Mine)
        {
            return api.MyMatches(this.CurrentUser!.Session, token);
        }
        return filter.Parish is { } parish
            ? api.ParishMatches(parish, token)
            : api.Matches(filter.Tournament, filter.Team, token);
    }

    [HttpGet("/classifiche")]
    [HttpGet("/classifica", Order = 1)]
    [SitemapInclude]
    [PublicPage("Classifica delle parrocchie e tornei di Amichiamoci.")]
    public async Task<IActionResult> Rankings(CancellationToken token)
    {
        var parishes = api.Leaderboard(token);
        var tournaments = api.Tournaments(token);
        await Task.WhenAll(parishes, tournaments);
        return View(new RankingsPage(await parishes, await tournaments));
    }

    [HttpGet("/classifiche/tornei/{id:int:min(1)}")]
    [PublicPage("Classifica, squadre e partite di un torneo di Amichiamoci.")]
    public async Task<IActionResult> Tournament(int id, CancellationToken token)
    {
        var tournament = (await api.Tournaments(token)).FirstOrDefault(tournament => tournament.Id == id);
        if (tournament is null)
        {
            return NotFound();
        }

        var standings = api.Standings(id, token);
        var teams = api.Teams(parish: null, tournament: id, token);
        var filter = new MatchFilter(Day: null, Tournament: id, Parish: null, Team: null, Mine: false);
        var matches = LoadMatches(filter, token);
        await Task.WhenAll(standings, teams, matches);
        // Without the list of tournaments, the cards do not link to the page that contains them.
        var list = new MatchList(filter.Apply(await matches), []);
        return View(new TournamentPage(tournament, await standings, await teams, list));
    }

    [HttpGet("/parrocchie/{id:int:min(1)}")]
    [PublicPage("Squadre e partite di oggi di una parrocchia che partecipa ad Amichiamoci.")]
    public async Task<IActionResult> Parish(int id, CancellationToken token)
    {
        var parish = (await api.Edition(token)).Parishes.FirstOrDefault(parish => parish.Id == id);
        if (parish is null)
        {
            return NotFound();
        }

        var teams = api.Teams(parish: id, tournament: null, token);
        var today = api.TodayMatches(id, token);
        var tournaments = api.Tournaments(token);
        await Task.WhenAll(teams, today, tournaments);
        return View(new ParishPage(parish, await teams, new(await today, await tournaments)));
    }
}
