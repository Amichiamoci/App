namespace Amichiamoci.App.Models;

/// <summary>Filters read from the address of the fixtures page, so a filtered list can be shared or bookmarked.</summary>
public sealed record MatchFilter(DateOnly? Day, int? Tournament, int? Parish, int? Team, bool Mine)
{
    /// <summary>Applies the filters again locally, since each Staff API route supports only some of them.</summary>
    public Match[] Apply(IEnumerable<Match> matches) =>
    [
        .. matches
            .DistinctBy(match => match.Id)
            .Where(match => Day is null || match.Date == Day)
            .Where(match => Tournament is null || match.TournamentId == Tournament)
            .Where(match => Team is null || match.HomeTeam.Id == Team || match.AwayTeam.Id == Team)
            .OrderBy(match => match.Date ?? DateOnly.MaxValue)
            .ThenBy(match => match.Time ?? TimeOnly.MaxValue)
    ];
}
