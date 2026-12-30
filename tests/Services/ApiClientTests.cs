using System.Net;
using System.Text.Json;
using Amichiamoci.App.Configuration;
using Amichiamoci.App.Models;
using Amichiamoci.App.Services;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Amichiamoci.Tests.Services;

/// <summary>Checks what the client sends to the Staff API and how it reads each answer.</summary>
public class ApiClientTests
{
    private const string Session = "a+session&more";

    private static readonly PersonUpdate NewPerson = new(
        null, "Ada", "D'Àlò", new(2000, 2, 9), "Roma", "TSTTST00B29H501K", 1, new(2030, 4, 5), null, "app:///documenti/a.pdf");

    private readonly LogCollector log = new();
    private int attempts;

    private IApiClient Client(HttpMessageHandler handler, int readAttempts = 2) => new ApiClient(
        new HttpClient(handler) { BaseAddress = new(FakeStaffApi.Url) },
        Options.Create(new AppConfiguration
        {
            ApiBaseUrl = FakeStaffApi.Url,
            ApiToken = FakeStaffApi.Token,
            PublicBaseUrl = Browser.Site,
            ReadAttempts = readAttempts
        }),
        Options.Create(new CacheConfiguration()),
        LoggerFactory.Create(logging => logging.AddProvider(log)).CreateLogger<ApiClient>());

    /// <summary>A client whose attempts receive these answers in order, and then the last one again.</summary>
    private IApiClient Replying(params (HttpStatusCode Status, string Body)[] replies) => Client(new StubHandler(_ =>
    {
        var (status, body) = replies[Math.Min(attempts++, replies.Length - 1)];
        return new HttpResponseMessage(status) { Content = new StringContent(body) };
    }));

    /// <summary>Every method with the request that the documentation of the Staff API expects.</summary>
    public static TheoryData<string, Func<IApiClient, Task>, string, string> Requests { get; } = new()
    {
        { nameof(IApiClient.LoginWithPassword), api => api.LoginWithPassword("a@b.it", "p+w&d=1", "2001:db8::1", default), "POST login", "email=a@b.it|password=p+w&d=1|ipAddress=2001:db8::1" },
        { nameof(IApiClient.LoginWithPassword), api => api.LoginWithPassword("a@b.it", "password", null, default), "POST login", "email=a@b.it|password=password" },
        { nameof(IApiClient.LoginWithOpenId), api => api.LoginWithOpenId("a@b.it", null, default), "POST login", "email=a@b.it|trusted_source=OpenID" },
        { nameof(IApiClient.Register), api => api.Register("a@b.it", "password", "https://app/x", default), "POST register", "email=a@b.it|password=password|url_base=https://app/x" },
        { nameof(IApiClient.Verify), api => api.Verify("link", "192.0.2.1", default), "POST verify", "token=link|ipAddress=192.0.2.1" },
        { nameof(IApiClient.RecoverPassword), api => api.RecoverPassword("a@b.it", "https://app/x", default), "POST recover_password", "email=a@b.it|url_base=https://app/x" },
        { nameof(IApiClient.ResetPassword), api => api.ResetPassword("link", "password", default), "POST reset_password", "token=link|new_password=password" },
        { nameof(IApiClient.ChangePassword), api => api.ChangePassword("a@b.it", "old", "new", default), "POST change_password", "email=a@b.it|old_password=old|new_password=new" },
        { nameof(IApiClient.Edition), api => api.Edition(default), "GET edition", "" },
        { nameof(IApiClient.Leaderboard), api => api.Leaderboard(default), "GET leaderboard", "" },
        { nameof(IApiClient.Tournaments), api => api.Tournaments(default), "GET tournaments", "" },
        { nameof(IApiClient.Standings), api => api.Standings(5, default), "GET tournament_standings", "tournament_id=5" },
        { nameof(IApiClient.Teams), api => api.Teams(12, null, default), "GET teams", "parish_id=12" },
        { nameof(IApiClient.Teams), api => api.Teams(null, 5, default), "GET teams", "tournament_id=5" },
        { nameof(IApiClient.Matches), api => api.Matches(null, null, default), "GET matches", "" },
        { nameof(IApiClient.Matches), api => api.Matches(5, 20, default), "GET matches", "tournament_id=5|team_id=20" },
        { nameof(IApiClient.ParishMatches), api => api.ParishMatches(12, default), "GET parish_matches", "parish_id=12" },
        { nameof(IApiClient.TodayMatches), api => api.TodayMatches(12, default), "GET today_matches", "parish_id=12" },
        { nameof(IApiClient.LiveMatches), api => api.LiveMatches(default), "GET live_matches", "" },
        { nameof(IApiClient.Events), api => api.Events(default), "GET events", "" },
        { nameof(IApiClient.MyPeople), api => api.MyPeople(Session, default), "GET my_data", $"session={Session}" },
        { nameof(IApiClient.MyTeams), api => api.MyTeams(Session, default), "GET my_teams", $"session={Session}" },
        { nameof(IApiClient.MyMatches), api => api.MyMatches(Session, default), "GET my_matches", $"session={Session}" },
        { nameof(IApiClient.SavePerson), api => api.SavePerson(Session, NewPerson, default), "POST save_person", $"session={Session}|firstName=Ada|lastName=D'Àlò|birthDate=2000-02-09|birthPlace=Roma|taxCode=TSTTST00B29H501K|documentTypeId=1|documentExpiry=2030-04-05|documentUri=app:///documenti/a.pdf" },
        { nameof(IApiClient.SavePerson), api => api.SavePerson(Session, NewPerson with { Id = 7, Phone = "+39 1", DocumentUri = null }, default), "POST save_person", $"session={Session}|id=7|firstName=Ada|lastName=D'Àlò|birthDate=2000-02-09|birthPlace=Roma|taxCode=TSTTST00B29H501K|documentTypeId=1|documentExpiry=2030-04-05|phone=+39 1" },
        { nameof(IApiClient.SaveParticipant), api => api.SaveParticipant(Session, new(7, 2026, 12, "M", null), default), "POST save_participant", $"session={Session}|personId=7|editionYear=2026|parishId=12|shirtSize=M" },
        { nameof(IApiClient.SaveParticipant), api => api.SaveParticipant(Session, new(7, 2026, 12, "M", 8, "app:///certificati/a.pdf"), default), "POST save_participant", $"session={Session}|personId=7|editionYear=2026|parishId=12|shirtSize=M|guardianId=8|certificateUri=app:///certificati/a.pdf" },
        { nameof(IApiClient.RegisterEvent), api => api.RegisterEvent(Session, new(2, 7, 3, "Celiachia"), default), "POST register_event", $"session={Session}|person_id=7|event_id=2|attendees=3|food_needs=Celiachia" }
    };

    [Theory]
    [MemberData(nameof(Requests), DisableDiscoveryEnumeration = true)]
    public async Task RequestsFollowTheDocumentation(string method, Func<IApiClient, Task> call, string request, string fields)
    {
        var sent = "";
        var client = Client(new StubHandler(async message =>
        {
            Assert.Equal(FakeStaffApi.Token, message.Headers.GetValues("App-Bearer").Single());
            var form = message.Content is null ? message.RequestUri!.Query : await message.Content.ReadAsStringAsync();
            var values = QueryHelpers.ParseQuery(form).Select(field => $"{field.Key}={field.Value}");
            sent = $"{message.Method} {message.RequestUri!.AbsolutePath} {string.Join('|', values)}";
            return new(HttpStatusCode.Forbidden);
        }));
        await Assert.ThrowsAsync<ApiException>(() => call(client));
        Assert.True(sent == $"{request.Replace(" ", " /base/api/")} {fields}", $"{method} sent {sent}");
    }

    /// <summary>Fails when a new method has no example above.</summary>
    [Fact]
    public void EveryRequestIsChecked() =>
        Assert.Equal(
            typeof(IApiClient).GetMethods().Select(method => method.Name).Order(),
            Requests.Select(row => (string)row[0]).Distinct().Order());

    [Fact]
    public async Task ReadsEveryPublicAnswer()
    {
        var staffApi = new FakeStaffApi();
        var client = Client(staffApi);

        var edition = await client.Edition(default);
        Assert.Equal((2026, "Motto di prova", true), (edition.Year, edition.Motto, edition.AcceptsRegistrations));
        Assert.Equal([true, false], edition.Fields.Select(venue => venue.HasCoordinates));
        Assert.Equal("drive:///", edition.Storage.Preferred);

        var matches = await client.Matches(null, null, default);
        Assert.Equal((new DateOnly(2026, 6, 20), new TimeOnly(17, 30)), (matches[0].Date, matches[0].Time));
        Assert.Equal([new("25", "18"), new("25", "22")], matches[0].Scores);
        Assert.Equal(SportArea.Volleyball, matches[0].HomeTeam.Sport.Area);
        Assert.Equal((null, null, 30), (matches[1].Date, matches[1].Time, matches[1].ForfeitWinnerTeamId));

        Assert.Equal([18, null], (await client.Leaderboard(default)).Select(parish => parish.Points));
        Assert.Equal(3, Assert.Single(await client.Tournaments(default)).TeamCount);
        Assert.Equal(3, Assert.Single(await client.Standings(5, default)).Points);
        Assert.Equal("Aquile", Assert.Single(await client.Teams(12, null, default)).TeamName);
        Assert.Empty(await client.LiveMatches(default));

        var events = await client.Events(default);
        Assert.Equal(new DateTime(2026, 7, 1, 20, 0, 0), events[0].StartsAt);
        Assert.Equal([true, false], events.Select(item => item.AcceptsRegistrations));
    }

    [Fact]
    public async Task ReadsTheAnswersAboutAUser()
    {
        var staffApi = new FakeStaffApi();
        var client = Client(staffApi);
        var login = await client.LoginWithPassword(" ADA@example.invalid ", staffApi.Ada.Password, null, default);
        Assert.Equal("ada@example.invalid", login.Email);

        var people = await client.MyPeople(login.Session, default);
        Assert.Equal(["Ada Prova", "Leo Prova"], people.Select(person => person.Name));
        Assert.Null(people[0].Participation);
        await client.SaveParticipant(login.Session, new(103, 2026, 12, "S", 101), default);
        var participation = (await client.MyPeople(login.Session, default))[1].Participation;
        Assert.Equal(new(103, 2026, 12, "S", 101, false), participation);
    }

    /// <summary>The Staff Panel can be updated before the app, and add fields to its answers.</summary>
    [Fact]
    public async Task NewFieldsAreIgnoredInEveryAnswer() =>
        Assert.Equal(await ReadEverything(new()), await ReadEverything(new() { HasNewFields = true }));

    private async Task<string> ReadEverything(FakeStaffApi staffApi)
    {
        var client = Client(staffApi);
        staffApi.Ada.Teams.Add(staffApi.Public["teams"][0]!.DeepClone());
        staffApi.Ada.Matches.Add(staffApi.Public["matches"][0]!.DeepClone());
        staffApi.Public["live_matches"] = staffApi.Public["matches"].DeepClone();

        await client.Register("eva@example.invalid", "password", Browser.Site, default);
        await client.RecoverPassword(staffApi.Bruno.Email, Browser.Site, default);
        await client.ResetPassword("recovery-link", "password", default);
        await client.ChangePassword(staffApi.Bruno.Email, "password", "new password", default);
        var session = (await client.LoginWithPassword(staffApi.Ada.Email, staffApi.Ada.Password, null, default)).Session;
        await client.RegisterEvent(session, new(2, 101, 1, null), default);
        return JsonSerializer.Serialize(new object[]
        {
            await client.Verify("registration-link", null, default),
            await client.LoginWithOpenId(staffApi.Bruno.Email, null, default),
            await client.Edition(default),
            await client.Leaderboard(default),
            await client.Tournaments(default),
            await client.Standings(5, default),
            await client.Teams(null, null, default),
            await client.Matches(null, null, default),
            await client.ParishMatches(12, default),
            await client.TodayMatches(12, default),
            await client.LiveMatches(default),
            await client.Events(default),
            await client.SavePerson(session, NewPerson, default),
            await client.SaveParticipant(session, new(103, 2026, 12, "S", 101), default),
            await client.MyPeople(session, default),
            await client.MyTeams(session, default),
            await client.MyMatches(session, default)
        });
    }

    [Fact]
    public async Task MissingEditionIsNotAnError()
    {
        var staffApi = new FakeStaffApi();
        staffApi.Public["edition"]["edition"] = null;
        var edition = await Client(staffApi).Edition(default);
        Assert.Null(edition.Year);
        Assert.False(edition.AcceptsRegistrations);
    }

    /// <summary>An unusable answer must never look like an empty list.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[null]")]
    [InlineData("{}")]
    [InlineData("<html>Errore</html>")]
    [InlineData("""[{"id":5}]""")]
    [InlineData("""[{"id":5,"name":null,"sport":{"id":2,"name":"Pallavolo","area":"Pallavolo"},"type":"","teamCount":1,"matchCount":1,"matchesWithResults":1}]""")]
    [InlineData("""[{"id":5,"name":"","sport":{"id":2,"name":"Tennis","area":"Tennis"},"type":"","teamCount":1,"matchCount":1,"matchesWithResults":1}]""")]
    public async Task UnusableAnswersAreFailures(string body)
    {
        var error = await Assert.ThrowsAsync<ApiException>(() => Replying((HttpStatusCode.OK, body)).Tournaments(default));
        Assert.Null(error.Status);
        Assert.False(error.Rejected);
    }

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    public async Task ReadsAreRepeatedAfterATemporaryFailure(HttpStatusCode status)
    {
        Assert.Empty(await Replying((status, ""), (HttpStatusCode.OK, "[]")).Tournaments(default));
        Assert.Equal(2, attempts);
    }

    [Fact]
    public async Task ReadsStopAfterTheConfiguredAttempts()
    {
        var client = Client(new StubHandler(_ =>
        {
            attempts++;
            return new HttpResponseMessage(HttpStatusCode.BadGateway);
        }), readAttempts: 3);
        Assert.Equal(HttpStatusCode.BadGateway, (await Assert.ThrowsAsync<ApiException>(() => client.Tournaments(default))).Status);
        Assert.Equal(3, attempts);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, true)]
    [InlineData(HttpStatusCode.Unauthorized, false)]
    [InlineData(HttpStatusCode.Forbidden, true)]
    [InlineData(HttpStatusCode.NotFound, false)]
    [InlineData(HttpStatusCode.Redirect, false)]
    public async Task RefusedReadsAreNotRepeated(HttpStatusCode status, bool rejected)
    {
        var error = await Assert.ThrowsAsync<ApiException>(() => Replying((status, "")).Tournaments(default));
        Assert.Equal((status, rejected, 1), (error.Status, error.Rejected, attempts));
    }

    /// <summary>The Staff API may have applied a write whose answer was lost.</summary>
    [Fact]
    public async Task WritesAreNeverRepeated()
    {
        await Assert.ThrowsAsync<ApiException>(() => Replying((HttpStatusCode.BadGateway, "")).SavePerson(Session, NewPerson, default));
        Assert.Equal(1, attempts);

        var unreachable = Client(new StubHandler(HttpResponseMessage (_) =>
        {
            attempts++;
            throw new HttpRequestException();
        }));
        var error = await Assert.ThrowsAsync<ApiException>(() => unreachable.RegisterEvent(Session, new(2, 7, 1, null), default));
        Assert.Equal((null, false, 2), (error.Status, error.Rejected, attempts));
    }

    [Fact]
    public async Task TimeoutsAreFailuresButCancelledVisitsAreNot()
    {
        var client = Client(new StubHandler(HttpResponseMessage (_) => throw new TaskCanceledException()));
        await Assert.ThrowsAsync<ApiException>(() => client.Tournaments(default));

        using var closed = new CancellationTokenSource();
        await closed.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.Tournaments(closed.Token));
    }

    [Fact]
    public async Task FailuresAreLoggedWithoutCredentials()
    {
        await Assert.ThrowsAsync<ApiException>(() => Replying((HttpStatusCode.InternalServerError, "detail")).MyPeople(Session, default));
        Assert.Contains("my_data", log.Text);
        Assert.Contains("InternalServerError", log.Text);
        Assert.DoesNotContain("session", log.Text);
        Assert.DoesNotContain(FakeStaffApi.Token, log.Text);
        Assert.DoesNotContain("detail", log.Text);
    }
}
