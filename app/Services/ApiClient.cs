using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Amichiamoci.App.Configuration;
using Amichiamoci.App.Models;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Options;

namespace Amichiamoci.App.Services;

public sealed class ApiClient(
    HttpClient http,
    IOptions<AppConfiguration> settings,
    IOptions<CacheConfiguration> lifetimes,
    ILogger<ApiClient> logger,
    HybridCache? cache = null
) : IApiClient
{
    /// <summary>
    /// Requires the fields that the app uses and ignores any other.
    /// A Staff Panel that adds fields to its answers can therefore be updated before the app.
    /// </summary>
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Skip,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true
    };

    public Task<StaffApiLogin> LoginWithPassword(string email, string password, string? clientIp, CancellationToken token) =>
        Post<StaffApiLogin>("login", token, ("email", email), ("password", password), ("ipAddress", clientIp));

    public Task<StaffApiLogin> LoginWithOpenId(string email, string? clientIp, CancellationToken token) =>
        Post<StaffApiLogin>("login", token, ("email", email), ("trusted_source", "OpenID"), ("ipAddress", clientIp));

    public Task Register(string email, string password, string linkUrl, CancellationToken token) =>
        Post<Acknowledgment>("register", token, ("email", email), ("password", password), ("url_base", linkUrl));

    public Task<StaffApiLogin> Verify(string registrationToken, string? clientIp, CancellationToken token) =>
        Post<StaffApiLogin>("verify", token, ("token", registrationToken), ("ipAddress", clientIp));

    public Task RecoverPassword(string email, string linkUrl, CancellationToken token) =>
        Post<Acknowledgment>("recover_password", token, ("email", email), ("url_base", linkUrl));

    public Task ResetPassword(string recoveryToken, string newPassword, CancellationToken token) =>
        Post<Acknowledgment>("reset_password", token, ("token", recoveryToken), ("new_password", newPassword));

    public Task ChangePassword(string email, string oldPassword, string newPassword, CancellationToken token) =>
        Post<Acknowledgment>("change_password", token,
            ("email", email), ("old_password", oldPassword), ("new_password", newPassword));

    public Task<EditionStatus> Edition(CancellationToken token, bool fresh) =>
        Info<EditionStatus>("edition", token, fresh);

    public Task<ParishRank[]> Leaderboard(CancellationToken token) =>
        Results<ParishRank[]>("leaderboard", token);

    public Task<Tournament[]> Tournaments(CancellationToken token) =>
        Results<Tournament[]>("tournaments", token);

    public Task<TeamRank[]> Standings(int tournament, CancellationToken token) =>
        Results<TeamRank[]>("tournament_standings", token, ("tournament_id", tournament));

    public Task<TeamEntry[]> Teams(int? parish, int? tournament, CancellationToken token) =>
        Info<TeamEntry[]>("teams", token, fresh: false, ("parish_id", parish), ("tournament_id", tournament));

    public Task<Match[]> Matches(int? tournament, int? team, CancellationToken token) =>
        Results<Match[]>("matches", token, ("tournament_id", tournament), ("team_id", team));

    public Task<Match[]> ParishMatches(int parish, CancellationToken token) =>
        Results<Match[]>("parish_matches", token, ("parish_id", parish));

    public Task<Match[]> TodayMatches(int parish, CancellationToken token) =>
        Results<Match[]>("today_matches", token, ("parish_id", parish));

    public Task<Match[]> LiveMatches(CancellationToken token) =>
        Results<Match[]>("live_matches", token);

    public Task<ScheduledEvent[]> Events(CancellationToken token, bool fresh) =>
        Info<ScheduledEvent[]>("events", token, fresh);

    public async Task<Person[]> MyPeople(string session, CancellationToken token) =>
        (await Get<ManagedPeople>("my_data", token, ("session", session))).People;

    public Task<TeamEntry[]> MyTeams(string session, CancellationToken token) =>
        Get<TeamEntry[]>("my_teams", token, ("session", session));

    public Task<Match[]> MyMatches(string session, CancellationToken token) =>
        Get<Match[]>("my_matches", token, ("session", session));

    public Task<Person> SavePerson(string session, PersonUpdate person, CancellationToken token) =>
        Post<Person>("save_person", token,
            ("session", session),
            ("id", person.Id),
            ("firstName", person.FirstName),
            ("lastName", person.LastName),
            ("birthDate", person.BirthDate),
            ("birthPlace", person.BirthPlace),
            ("taxCode", person.TaxCode),
            ("documentTypeId", person.DocumentTypeId),
            ("documentExpiry", person.DocumentExpiry),
            ("phone", person.Phone),
            ("documentUri", person.DocumentUri));

    public Task<Participation> SaveParticipant(string session, ParticipantUpdate participant, CancellationToken token) =>
        Post<Participation>("save_participant", token,
            ("session", session),
            ("personId", participant.PersonId),
            ("editionYear", participant.EditionYear),
            ("parishId", participant.ParishId),
            ("shirtSize", participant.ShirtSize),
            ("guardianId", participant.GuardianId),
            ("certificateUri", participant.CertificateUri));

    public Task RegisterEvent(string session, EventSignup signup, CancellationToken token) =>
        Post<EventRegistration>("register_event", token,
            ("session", session),
            ("person_id", signup.PersonId),
            ("event_id", signup.EventId),
            ("attendees", signup.Attendees),
            ("food_needs", signup.FoodNeeds));

    /// <summary>Reads information that organizers rarely change.</summary>
    private Task<T> Info<T>(string route, CancellationToken token, bool fresh, params (string Name, object? Value)[] query) =>
        GetShared<T>(route, lifetimes.Value.InfoSeconds, fresh, token, query);

    /// <summary>Reads matches and standings, which change during the event.</summary>
    private Task<T> Results<T>(string route, CancellationToken token, params (string Name, object? Value)[] query) =>
        GetShared<T>(route, lifetimes.Value.ResultsSeconds, fresh: false, token, query);

    /// <summary>
    /// Reads public information through the cache, when there is one.
    /// Concurrent requests share one call to the Staff API, and only successful answers are stored.
    /// Never use it for a route that needs a session.
    /// </summary>
    private async Task<T> GetShared<T>(
        string route, int seconds, bool fresh, CancellationToken token, (string Name, object? Value)[] query)
    {
        if (cache is null)
        {
            return await Get<T>(route, token, query);
        }

        // Keep the entries only in Redis, so that every instance shows the same data.
        var flags = HybridCacheEntryFlags.DisableLocalCache;
        if (fresh)
        {
            flags |= HybridCacheEntryFlags.DisableDistributedCacheRead;
        }
        return await cache.GetOrCreateAsync(
            QueryHelpers.AddQueryString(route, Fields(query)),
            async cancellation => await Get<T>(route, cancellation, query),
            new HybridCacheEntryOptions { Expiration = TimeSpan.FromSeconds(seconds), Flags = flags },
            cancellationToken: token);
    }

    /// <summary>Repeats a failed read after a short pause, unless the Staff API has definitely refused it.</summary>
    private async Task<T> Get<T>(string route, CancellationToken token, params (string Name, object? Value)[] query)
    {
        var url = QueryHelpers.AddQueryString($"api/{route}", Fields(query));
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await Send<T>(route, new HttpRequestMessage(HttpMethod.Get, url), token);
            }
            catch (ApiException error) when (error.Temporary && attempt < settings.Value.ReadAttempts)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(150 * attempt), token);
            }
        }
    }

    /// <summary>Sends a write once, because the Staff API may have applied it even when the reply is lost.</summary>
    private Task<T> Post<T>(string route, CancellationToken token, params (string Name, object? Value)[] fields) =>
        Send<T>(route, new HttpRequestMessage(HttpMethod.Post, $"api/{route}")
        {
            Content = new FormUrlEncodedContent(Fields(fields))
        }, token);

    private async Task<T> Send<T>(string route, HttpRequestMessage message, CancellationToken token)
    {
        using var request = message;
        request.Headers.Add("App-Bearer", settings.Value.ApiToken);
        try
        {
            using var response = await http.SendAsync(request, token);
            if (response.StatusCode != HttpStatusCode.OK)
            {
                throw new ApiException(response.StatusCode);
            }

            var value = await response.Content.ReadFromJsonAsync<T>(Json, token);
            if (value is null || value is Array items && items.Cast<object?>().Contains(null))
            {
                throw new JsonException("Unexpected null in the Staff API response.");
            }
            return value;
        }
        catch (Exception error) when (!token.IsCancellationRequested
            && error is ApiException or HttpRequestException or JsonException or NotSupportedException or OperationCanceledException)
        {
            var failure = error as ApiException ?? new ApiException();
            if (!failure.Rejected)
            {
                // The URL and body can hold credentials, so record only the route.
                logger.LogWarning("Staff API route {Route} failed with {Reason}.",
                    route, failure.Status?.ToString() ?? error.GetType().Name);
            }
            throw failure;
        }
    }

    /// <summary>Formats values as the contract requires and omits the ones that are not set.</summary>
    private static Dictionary<string, string?> Fields((string Name, object? Value)[] values) => values
        .Where(field => field.Value is not null)
        .ToDictionary(field => field.Name, field => field.Value switch
        {
            DateOnly date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            IFormattable value => value.ToString(null, CultureInfo.InvariantCulture),
            var value => value?.ToString()
        });
}
