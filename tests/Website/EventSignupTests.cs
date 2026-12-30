using System.Net;

namespace Amichiamoci.Tests.Website;

public sealed class EventSignupTests : IDisposable
{
    private readonly FakeStaffApi staffApi = new();
    private readonly AppInstance app;
    private readonly Browser browser;

    public EventSignupTests() => browser = new(app = new(staffApi));

    public void Dispose() => app.Dispose();

    [Fact]
    public async Task AGuestLogsInAndThenSignsUp()
    {
        var login = await (await browser.Open("/eventi")).Follow("Segnala partecipazione");
        Assert.Equal("Accedi", login.Heading);
        var signup = await login.Submit("Accedi", ("Indirizzo email", staffApi.Ada.Email), ("Password", staffApi.Ada.Password));
        Assert.Equal("Cena", signup.Heading);

        var page = await signup.Submit("Segnala partecipazione",
            ("Persona di riferimento", "Leo Prova"), ("Numero di partecipanti", "3"),
            ("Allergie o esigenze alimentari (facoltativo)", " Celiachia "));
        Assert.Equal(("/eventi", "Partecipazione a «Cena» registrata."), (page.Address, page.Notice));
        var fields = Assert.Single(staffApi.Changes).Fields;
        Assert.Equal(("103", "2", "3", "Celiachia"), (fields["person_id"], fields["event_id"], fields["attendees"], fields["food_needs"]));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("1001")]
    [InlineData("molti")]
    public async Task TheNumberOfPeopleIsChecked(string attendees)
    {
        await browser.Login(staffApi.Ada);
        var page = await (await browser.Open("/eventi/2/partecipa")).Submit("Segnala partecipazione", ("Numero di partecipanti", attendees));
        Assert.Single(page.Errors);
        Assert.Empty(staffApi.Changes);
    }

    [Fact]
    public async Task ClosedEventsRefuseSignups()
    {
        await browser.Login(staffApi.Ada);
        Assert.Contains("Le iscrizioni a questo evento sono chiuse.", (await browser.Open("/eventi/3/partecipa")).Text);
        await browser.Post("/eventi/3/partecipa", ("Form.PersonId", "101"), ("Form.Attendees", "1"));
        Assert.Equal(HttpStatusCode.NotFound, (await browser.Open("/eventi/99/partecipa")).Status);
        Assert.Empty(staffApi.Changes);
    }

    [Fact]
    public async Task AnUncertainSignupIsSentOnceAndExplained()
    {
        await browser.Login(staffApi.Ada);
        staffApi.Failures["register_event"] = (HttpStatusCode.BadGateway, "");
        var page = await (await browser.Open("/eventi/2/partecipa")).Submit("Segnala partecipazione");
        Assert.StartsWith("Non sappiamo se", Assert.Single(page.Errors));
        Assert.Single(staffApi.Changes);
    }

    [Fact]
    public async Task SomeoneMustBeRegisteredFirst()
    {
        staffApi.Ada.People.Clear();
        await browser.Login(staffApi.Ada);
        var page = await (await browser.Open("/eventi/2/partecipa")).Follow("Aggiungi persona");
        Assert.Equal("Aggiungi persona", page.Heading);
    }
}
