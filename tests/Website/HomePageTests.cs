using System.Net;

namespace Amichiamoci.Tests.Website;

public sealed class HomePageTests : IDisposable
{
    private readonly FakeStaffApi staffApi = new();
    private readonly AppInstance app;
    private readonly Browser browser;

    public HomePageTests() => browser = new(app = new(staffApi));

    public void Dispose() => app.Dispose();

    [Fact]
    public async Task GuestsAreInvitedToLogIn()
    {
        var page = await browser.Open("/");
        Assert.Contains("per vedere le partite delle tue squadre", page.Text);
        Assert.NotNull(page.Document.QuerySelector("#login-dialog"));
        Assert.Null((await browser.Open("/accedi")).Document.QuerySelector("#login-dialog"));

        page = await browser.Login(staffApi.Ada);
        Assert.Equal("/", page.Address);
        Assert.Null(page.Document.QuerySelector("#login-dialog"));
        Assert.Contains("Nessuna partita in programma per te oggi.", page.Text);
    }

    [Fact]
    public async Task PersonalMatchesOfTodayComeFirst()
    {
        // The Staff API could repeat a match in which two managed people play.
        var match = Fixtures.Match(70, "Squadra di oggi", "Falchi", $"{DateTime.Today:yyyy-MM-dd}");
        staffApi.Ada.Matches.Add(match);
        staffApi.Ada.Matches.Add(match.DeepClone());

        var page = await browser.Login(staffApi.Ada);
        Assert.Contains("Squadra di oggi", Assert.Single(page.Texts("[aria-labelledby=personal-heading] .match-card")));
        Assert.Equal(["Le tue partite di oggi", "Partite in evidenza"], page.Texts("main section h2"));

        staffApi.Ada.Matches.Clear();
        Assert.Equal(["Partite in evidenza", "Le tue partite di oggi"], (await browser.Open("/")).Texts("main section h2"));
    }

    [Fact]
    public async Task PublicContentSurvivesAFailureOfThePersonalMatches()
    {
        await browser.Login(staffApi.Ada);
        staffApi.Failures["my_matches"] = (HttpStatusCode.InternalServerError, "");
        var page = await browser.Open("/");
        Assert.Equal(HttpStatusCode.OK, page.Status);
        Assert.Contains("Partite personali non disponibili", page.Text);
        Assert.NotNull(browser.Session);
    }

    [Fact]
    public async Task BannerIsSmallerOnTheNextVisitToTheSameEdition()
    {
        async Task<bool> Compact() => (await browser.Open("/")).Document.QuerySelector(".hero.compact") is not null;
        Assert.False(await Compact());
        Assert.True(await Compact());
        staffApi.Public["edition"]["edition"]!["year"] = 2027;
        Assert.False(await Compact());
    }

    [Fact]
    public async Task RegistrationStatusFollowsTheEdition()
    {
        Assert.Contains("Iscrizioni aperte", (await browser.Open("/")).Texts(".hero .sticker"));
        staffApi.Public["edition"]["participantsOpen"] = false;
        Assert.Contains("Iscrizioni chiuse", (await browser.Open("/")).Texts(".hero .sticker"));
    }
}
