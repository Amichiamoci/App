using System.Net;
using System.Text.Json.Nodes;

namespace Amichiamoci.Tests.Website;

/// <summary>What a visitor without an account reads and does.</summary>
public sealed class PublicPagesTests : IDisposable
{
    private readonly FakeStaffApi staffApi = new();
    private readonly AppInstance app;
    private readonly Browser browser;

    public PublicPagesTests() => browser = new(app = new(staffApi));

    public void Dispose() => app.Dispose();

    [Theory]
    [InlineData("/", "Edizione 2026 Motto di prova")]
    [InlineData("/partite", "Partite")]
    [InlineData("/classifiche", "Classifiche")]
    [InlineData("/classifiche/tornei/5", "Torneo Test")]
    [InlineData("/parrocchie/12", "San Test")]
    [InlineData("/eventi", "Eventi")]
    [InlineData("/mappa", "Mappa")]
    [InlineData("/account", "Account")]
    [InlineData("/crediti", "Crediti")]
    [InlineData("/accedi", "Accedi")]
    [InlineData("/crea-account", "Crea un account")]
    [InlineData("/recupera-password", "Recupera password")]
    public async Task GuestsCanOpenEveryPublicPage(string address, string heading)
    {
        var page = await browser.Open(address);
        Assert.Equal((HttpStatusCode.OK, address), (page.Status, page.Address));
        Assert.StartsWith(heading, page.Heading);
        Assert.Equal("it-IT", page.Document.DocumentElement.GetAttribute("lang"));
    }

    [Fact]
    public async Task MatchCardsShowScoresForfeitsAndMissingDates()
    {
        var page = await browser.Open("/partite");
        Assert.Equal(["sab 20 giu · 17:30", "Da definire"], page.Texts(".match-card .sticker"));
        Assert.Equal(["Aquile 25 · 25", "Falchi 18 · 22", "Gabbiani", "Falchi"], page.Texts(".match-card .match-team"));
        Assert.Equal(["Vittoria a tavolino · Falchi"], page.Texts(".match-card p"));
    }

    [Theory]
    [InlineData("Calcio", "tone-green", "ti-ball-football")]
    [InlineData("Pallavolo", "tone-azure", "ti-ball-volleyball")]
    [InlineData("Basket", "tone-orange", "ti-ball-basketball")]
    public async Task SportsAreRecognizable(string area, string tone, string icon)
    {
        staffApi.Public["matches"][0]!["homeTeam"]!["sport"]!["area"] = area;
        var card = (await browser.Open("/partite")).Document.QuerySelector(".match-card")!;
        Assert.Contains(tone, card.ClassList);
        Assert.NotNull(card.QuerySelector($".tile .{icon}"));
    }

    [Fact]
    public async Task VisitorsCanFilterTheMatches()
    {
        var page = await browser.Open("/partite");
        page = await page.Submit("Filtra", ("Giorno", "2026-06-20"), ("Torneo", "Torneo Test"));
        Assert.Contains("Aquile", Assert.Single(page.Texts(".match-card")));
        // The filters stay in the form and in the address, so that the list can be shared.
        Assert.Equal("2026-06-20", page.Field("Giorno").GetAttribute("value"));
        Assert.Contains("day=2026-06-20", page.Address);

        page = await page.Submit("Filtra", ("Giorno", "2026-06-19"));
        Assert.Empty(page.Texts(".match-card"));
        Assert.Contains("Nessuna partita corrisponde ai filtri scelti.", page.Text);
    }

    [Fact]
    public async Task VisitorsCanFollowATeam()
    {
        var page = await (await browser.Open("/partite")).Follow("Gabbiani");
        Assert.Equal("Partite di Gabbiani", page.Heading);
        Assert.Single(page.Texts(".match-card"));
    }

    [Fact]
    public async Task VisitorsReachATournamentAndAParishFromTheRankings()
    {
        var rankings = await browser.Open("/classifiche");
        Assert.Contains("Risultati: 1 su 2 partite", rankings.Text);
        // The order comes from the Staff API, also for parishes without points.
        Assert.True(rankings.Text.IndexOf("Santa Prova", StringComparison.Ordinal) < rankings.Text.IndexOf("San Test", StringComparison.Ordinal));

        var tournament = await rankings.Follow("Torneo Test");
        Assert.Equal("Torneo Test", tournament.Heading);
        Assert.Contains("Aquile", tournament.Texts("table")[0]);
        Assert.Equal(2, tournament.Texts(".match-card").Length);

        Assert.Equal("San Test", (await rankings.Follow("San Test")).Heading);
    }

    [Fact]
    public async Task MapListsAlsoTheVenuesWithoutCoordinates()
    {
        var page = await browser.Open("/mappa");
        Assert.Contains("Campo Due Indirizzo non disponibile.", page.Text);
        var venues = page.Document.QuerySelectorAll("[data-venue]");
        Assert.Equal(["43.5", null], venues.Select(venue => venue.GetAttribute("data-lat")));
        Assert.Equal(
            "https://www.openstreetmap.org/directions?to=43.5%2C10.3",
            Assert.Single(page.Document.QuerySelectorAll("[data-venue] a")).GetAttribute("href"));
    }

    [Fact]
    public async Task EventsOfferTheSignupOnlyWhileItIsOpen()
    {
        var cards = (await browser.Open("/eventi")).Document.QuerySelectorAll("main article");
        Assert.Contains("mercoledì 1 luglio · 20:00", cards[0].TextContent);
        Assert.Equal("Menu", cards[0].QuerySelector("strong:not(.date-tile *)")?.TextContent);
        Assert.Equal("/eventi/2/partecipa", cards[0].QuerySelector("a")?.GetAttribute("href"));
        Assert.Null(cards[1].QuerySelector("a"));
        Assert.Contains("Iscrizioni chiuse", cards[1].TextContent);
    }

    [Theory]
    [InlineData("/classifiche/tornei/99", HttpStatusCode.NotFound, "Pagina non trovata")]
    [InlineData("/parrocchie/99", HttpStatusCode.NotFound, "Pagina non trovata")]
    [InlineData("/inesistente", HttpStatusCode.NotFound, "Pagina non trovata")]
    public async Task UnknownPagesAreExplained(string address, HttpStatusCode status, string heading)
    {
        var page = await browser.Open(address);
        Assert.Equal((status, heading), (page.Status, page.Heading));
    }

    [Theory]
    [InlineData("/", "live_matches")]
    [InlineData("/partite", "matches")]
    [InlineData("/classifiche", "leaderboard")]
    [InlineData("/classifiche/tornei/5", "tournament_standings")]
    [InlineData("/parrocchie/12", "today_matches")]
    [InlineData("/eventi", "events")]
    [InlineData("/mappa", "edition")]
    public async Task OutagesAreNotShownAsEmptyLists(string address, string route)
    {
        staffApi.Failures[route] = (HttpStatusCode.BadGateway, "");
        var page = await browser.Open(address);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, page.Status);
        Assert.Equal("Servizio temporaneamente indisponibile", page.Heading);
    }

    [Fact]
    public async Task EveryPageOpensBeforeAnEditionExists()
    {
        staffApi.Public["edition"]["edition"] = null;
        foreach (var route in new[] { "leaderboard", "tournaments", "matches", "events" })
        {
            staffApi.Public[route] = new JsonArray();
        }
        Assert.Equal("Edizione da definire", (await browser.Open("/")).Heading);
        foreach (var address in new[] { "/partite", "/classifiche", "/eventi", "/mappa", "/account" })
        {
            Assert.Equal(HttpStatusCode.OK, (await browser.Open(address)).Status);
        }
    }

    /// <summary>htmx asks for the content alone when it moves between pages.</summary>
    [Fact]
    public async Task PartialRequestsReceiveOnlyTheContent()
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/partite");
        request.Headers.Add("HX-Target", "main#contenuto");
        var response = await browser.Send(request);
        var html = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("<html", html);
        Assert.Contains("<main id=\"contenuto\"", html);
        Assert.Contains("HX-Target", string.Join(',', response.Headers.Vary));

        Assert.DoesNotContain("<main", (await browser.Open("/in-evidenza")).Html);
    }

    [Fact]
    public async Task FooterShowsOnlyTheConfiguredSocialAccounts()
    {
        Assert.Null((await browser.Open("/")).Document.QuerySelector(".social-links"));
        using var configured = new AppInstance(staffApi) { { "SocialLinks:Instagram", "https://example.invalid/profilo" } };
        browser.App = configured;
        var link = Assert.Single((await browser.Open("/")).Document.QuerySelectorAll(".social-links a"));
        Assert.Equal(("https://example.invalid/profilo", "Seguici su Instagram"), (link.GetAttribute("href"), link.GetAttribute("aria-label")));
    }
}
