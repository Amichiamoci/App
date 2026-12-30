using System.Net;
using System.Text;
using Amichiamoci.App.Models;
using Amichiamoci.App.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Amichiamoci.Tests.Services;

/// <summary>Checks the client of the Staff API in two instances of the app around the same Redis.</summary>
public sealed class CacheTests : IDisposable
{
    private readonly FakeStaffApi staffApi = new();
    private readonly FakeRedis redis = new();
    private readonly AppInstance first;
    private readonly AppInstance second;
    private readonly IApiClient api;
    private readonly IApiClient other;

    public CacheTests()
    {
        first = new(staffApi) { Redis = redis };
        second = new(staffApi) { Redis = redis };
        api = first.Services.GetRequiredService<IApiClient>();
        other = second.Services.GetRequiredService<IApiClient>();
    }

    public void Dispose()
    {
        first.Dispose();
        second.Dispose();
    }

    [Fact]
    public async Task InstancesShareTheAnswers()
    {
        var edition = await api.Edition(default);
        Assert.Equivalent(edition, await other.Edition(default));
        Assert.Equivalent(await api.Matches(5, null, default), await other.Matches(5, null, default));
        Assert.Equal((1, 1), (staffApi.Count("edition"), staffApi.Count("matches")));
    }

    [Fact]
    public async Task ResultsExpireBeforeTheInformationThatRarelyChanges()
    {
        await Task.WhenAll(
            api.Edition(default), api.Events(default), api.Teams(12, null, default),
            api.Matches(null, null, default), api.LiveMatches(default), api.Leaderboard(default));
        TimeSpan[] Lifetimes(params string[] routes) =>
            [.. redis.Entries.Where(entry => routes.Contains(entry.Key.Split('?')[0])).Select(entry => entry.Value.Lifetime!.Value)];
        Assert.All(Lifetimes("edition", "events", "teams"), lifetime => Assert.Equal(6, lifetime.TotalHours, 0.01));
        Assert.All(Lifetimes("matches", "live_matches", "leaderboard"), lifetime => Assert.Equal(30, lifetime.TotalSeconds, 1.0));
        Assert.Equal(6, redis.Entries.Count);
    }

    [Fact]
    public async Task EachFilterHasItsOwnAnswer()
    {
        await api.Teams(12, null, default);
        await api.Teams(null, 12, default);
        await api.Teams(13, null, default);
        Assert.Equal(3, staffApi.Count("teams"));
    }

    [Fact]
    public async Task ConcurrentReadsShareOneRequest()
    {
        await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => api.Tournaments(default)));
        Assert.Equal(1, staffApi.Count("tournaments"));
    }

    [Fact]
    public async Task FreshReadsAlsoUpdateTheSharedAnswer()
    {
        await api.Edition(default);
        staffApi.Public["edition"]["participantsOpen"] = false;
        Assert.True((await other.Edition(default)).ParticipantsOpen);
        Assert.False((await api.Edition(default, fresh: true)).ParticipantsOpen);
        Assert.False((await other.Edition(default)).ParticipantsOpen);
    }

    [Fact]
    public async Task FailuresAreNotStored()
    {
        staffApi.Failures["matches"] = (HttpStatusCode.BadGateway, "");
        await Assert.ThrowsAsync<ApiException>(() => api.Matches(null, null, default));
        staffApi.Failures.Clear();
        Assert.Equal(2, (await api.Matches(null, null, default)).Length);
    }

    [Fact]
    public async Task PersonalAnswersAreNeverStored()
    {
        var session = (await api.LoginWithPassword(staffApi.Ada.Email, staffApi.Ada.Password, null, default)).Session;
        for (var visit = 0; visit < 2; visit++)
        {
            await Task.WhenAll(api.MyPeople(session, default), api.MyTeams(session, default), api.MyMatches(session, default));
        }
        Assert.Equal((2, 2, 2), (staffApi.Count("my_data"), staffApi.Count("my_teams"), staffApi.Count("my_matches")));
        Assert.Empty(redis.Entries);
    }

    [Fact]
    public async Task StoredAnswersHaveNoCredentials()
    {
        await api.Edition(default);
        var (key, (value, _)) = Assert.Single(redis.Entries);
        Assert.DoesNotContain(FakeStaffApi.Token, key + Encoding.UTF8.GetString(value));
    }

    [Fact]
    public async Task ReadsContinueWhileRedisIsUnreachable()
    {
        redis.Unreachable = true;
        await api.Edition(default);
        Assert.Equal(2026, (await api.Edition(default)).Year);
        Assert.Equal(2, staffApi.Count("edition"));
    }

    [Fact]
    public async Task WithoutRedisNothingIsCached()
    {
        using var uncached = new AppInstance(staffApi);
        var client = uncached.Services.GetRequiredService<IApiClient>();
        await client.Edition(default);
        await client.Edition(default);
        Assert.Equal(2, staffApi.Count("edition"));
    }
}
