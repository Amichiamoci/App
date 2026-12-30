using System.Net;

namespace Amichiamoci.Tests.Security;

/// <summary>Ada and Bruno use the same instances and the same cache, and must never reach each other's data.</summary>
public sealed class DataIsolationTests : IDisposable
{
    private readonly FakeStaffApi staffApi = new();
    private readonly AppInstance app;
    private readonly Browser ada;
    private readonly Browser bruno;

    public DataIsolationTests()
    {
        app = new(staffApi) { Redis = new() };
        ada = new(app);
        bruno = new(app);
    }

    public void Dispose() => app.Dispose();

    /// <summary>Every page that shows something about the signed-in user.</summary>
    private static string[] PersonalPages(FakeUser user) =>
    [
        "/", "/account", "/partite?mine=true", "/iscrizioni", "/eventi/2/partecipa",
        .. user.People.SelectMany(person => new[] { $"/iscrizioni/persona/{person["id"]}", $"/iscrizioni/iscrivi/{person["id"]}" })
    ];

    private async Task Login()
    {
        await ada.Login(staffApi.Ada);
        await bruno.Login(staffApi.Bruno);
        staffApi.Clear();
    }

    private static void AssertNothingOf(FakeUser other, Page page)
    {
        foreach (var secret in other.Secrets)
        {
            Assert.False(page.Html.Contains(secret, StringComparison.OrdinalIgnoreCase), $"{page.Address} contains {secret}.");
        }
    }

    [Fact]
    public async Task EachUserSeesOnlyTheirOwnData()
    {
        foreach (var user in new[] { staffApi.Ada, staffApi.Bruno })
        {
            user.Matches.Add(Fixtures.Match(70, user.Secrets[^1], "Falchi", $"{DateTime.Today:yyyy-MM-dd}"));
        }
        await Login();
        // Requests at the same time would reveal anything kept between two of them.
        await Task.WhenAll(Enumerable.Range(0, 5).SelectMany(_ => new[]
        {
            Visit(ada, staffApi.Ada, staffApi.Bruno),
            Visit(bruno, staffApi.Bruno, staffApi.Ada)
        }));

        async Task Visit(Browser browser, FakeUser user, FakeUser other)
        {
            var seen = "";
            foreach (var address in PersonalPages(user))
            {
                var page = await browser.Open(address);
                Assert.Equal((HttpStatusCode.OK, address), (page.Status, page.Address));
                AssertNothingOf(other, page);
                seen += page.Html;
            }
            // The check above means something only if the pages do show personal data.
            Assert.All(user.Secrets, secret => Assert.Contains(secret, seen));
        }
    }

    [Fact]
    public async Task GuestsSeeNothingAboutTheUsers()
    {
        await Login();
        await Task.WhenAll(PersonalPages(staffApi.Ada).Select(ada.Open));
        var guest = new Browser(app);
        foreach (var address in PersonalPages(staffApi.Ada))
        {
            var page = await guest.Open(address);
            AssertNothingOf(staffApi.Ada, page);
            AssertNothingOf(staffApi.Bruno, page);
        }
    }

    /// <summary>The answer is the same as for a person who does not exist.</summary>
    [Theory]
    [InlineData("/iscrizioni/persona/")]
    [InlineData("/iscrizioni/iscrivi/")]
    public async Task ThePeopleOfAnotherUserDoNotExist(string address)
    {
        await Login();
        var (hidden, missing) = (await bruno.Open(address + 101), await bruno.Open(address + 999));
        Assert.Equal(HttpStatusCode.NotFound, hidden.Status);
        Assert.Equal((missing.Status, missing.Text), (hidden.Status, hidden.Text));

        var response = await bruno.Post(address + 101,
            ("Form.FirstName", "Bruno"), ("Form.LastName", "Verdi"), ("Form.DocumentTypeId", "1"), ("Form.DocumentExpiry", "2030-04-05"),
            ("Form.ParishId", "12"), ("Form.ShirtSize", "M"), ("Form.PrivacyRead", "true"));
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Empty(staffApi.Changes);
    }

    [Fact]
    public async Task ThePeopleOfAnotherUserCannotBeChosenInAForm()
    {
        await Login();
        var page = await bruno.Follow(await bruno.Post("/eventi/2/partecipa", ("Form.PersonId", "101"), ("Form.Attendees", "1")), "/eventi");
        Assert.Equal(["Seleziona una persona tra quelle disponibili."], page.Errors);

        await bruno.Post("/iscrizioni/iscrivi/202",
            ("Form.ParishId", "12"), ("Form.ShirtSize", "M"), ("Form.GuardianId", "101"), ("Form.PrivacyRead", "true"));
        Assert.Empty(staffApi.Changes);
    }

    /// <summary>The app must take the identity from the cookie and the address, whatever else the browser sends.</summary>
    [Fact]
    public async Task FieldsAddedToAFormCannotChangeItsOwner()
    {
        await Login();
        await bruno.Post("/iscrizioni/persona/202?id=101&session=stolen",
            ("id", "101"), ("Form.Id", "101"), ("Form.PersonId", "101"), ("Person.Id", "101"),
            ("session", staffApi.Ada.Session!), ("Form.Session", staffApi.Ada.Session!), ("Form.Email", staffApi.Ada.Email),
            ("Form.TaxCode", "TSTTST00B29H501K"), ("taxCode", "TSTTST00B29H501K"), ("documentUri", "app:///documenti/altrui.pdf"),
            ("Form.FirstName", "Bruno"), ("Form.LastName", "Verdi"), ("Form.DocumentTypeId", "1"), ("Form.DocumentExpiry", "2030-04-05"));
        var fields = Assert.Single(staffApi.Changes).Fields;
        Assert.Equal(("202", "VRDBRN90A01H501U", staffApi.Bruno.Session), (fields["id"], fields["taxCode"], fields["session"]));
        Assert.DoesNotContain("documentUri", fields.Keys);

        staffApi.Clear();
        await bruno.Post("/account/password",
            ("Email", staffApi.Ada.Email), ("OldPassword", staffApi.Bruno.Password), ("Password", "password nuova"));
        Assert.Equal(staffApi.Bruno.Email, Assert.Single(staffApi.Changes).Fields["email"]);
        Assert.StartsWith("segreta", staffApi.Ada.Password);
    }

    [Fact]
    public async Task ANewUserOfTheSameBrowserSeesNothingOfThePreviousOne()
    {
        await ada.Login(staffApi.Ada);
        await Task.WhenAll(PersonalPages(staffApi.Ada).Select(ada.Open));
        await (await ada.Open("/account")).Submit("Esci");
        await ada.Login(staffApi.Bruno);
        foreach (var address in PersonalPages(staffApi.Bruno))
        {
            AssertNothingOf(staffApi.Ada, await ada.Open(address));
        }
    }
}
