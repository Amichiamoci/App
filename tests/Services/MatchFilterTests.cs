using Amichiamoci.App.Models;

namespace Amichiamoci.Tests.Services;

public class MatchFilterTests
{
    private static readonly MatchFilter Everything = new(null, null, null, null, false);

    private static Match Match(int id, string? date, string? time = null, int home = 1, int away = 2, int tournament = 5)
    {
        var sport = new Sport(1, "Calcio a 5", SportArea.Football);
        return new(id, tournament, date is null ? null : DateOnly.Parse(date), time is null ? null : TimeOnly.Parse(time),
            null, null, new(home, "A", sport), new(away, "B", sport), []);
    }

    private static int[] Ids(IEnumerable<Match> matches) => [.. matches.Select(match => match.Id)];

    [Fact]
    public void MatchesFollowTheCalendarAndThoseWithoutADateComeLast() =>
        Assert.Equal([3, 2, 4, 1], Ids(Everything.Apply(
        [
            Match(1, null),
            Match(2, "2026-06-21", "10:00"),
            Match(3, "2026-06-20", "18:00"),
            Match(4, "2026-06-21"),
            Match(3, "2026-06-20", "18:00")
        ])));

    [Fact]
    public void FiltersCanBeCombined()
    {
        Match[] matches =
        [
            Match(1, "2026-06-20", home: 7),
            Match(2, "2026-06-20", away: 7),
            Match(3, "2026-06-20"),
            Match(4, "2026-06-21", home: 7),
            Match(5, "2026-06-20", home: 7, tournament: 6)
        ];
        Assert.Equal([1, 2, 5, 4], Ids((Everything with { Team = 7 }).Apply(matches)));
        Assert.Equal([1, 2], Ids((Everything with { Team = 7, Tournament = 5, Day = new(2026, 6, 20) }).Apply(matches)));
    }
}
