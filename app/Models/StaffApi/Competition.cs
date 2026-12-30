namespace Amichiamoci.App.Models;

public sealed record Team(int Id, string Name, Sport Sport);

/// <summary>A team as listed by parish, tournament or signed-in user.</summary>
public sealed record TeamEntry(int TeamId, string TeamName, Sport Sport, int ParishId);

/// <summary>One set, half or period. The Staff API sends the values as text.</summary>
public sealed record Score(string Home, string Away);

public sealed record Match(
    int Id,
    int TournamentId,
    DateOnly? Date,
    TimeOnly? Time,
    Venue? Field,
    int? ForfeitWinnerTeamId,
    Team HomeTeam,
    Team AwayTeam,
    Score[] Scores
);

public sealed record Tournament(
    int Id,
    string Name,
    Sport Sport,
    string Type,
    int TeamCount,
    int MatchCount,
    int MatchesWithResults
);

public sealed record ParishRank(int ParishId, string ParishName, int? Points, int RankPosition);

public sealed record TeamRank(
    int TeamId,
    string TeamName,
    int ParishId,
    int? Points,
    int? MatchesRemaining,
    int? MatchesPlanned
);
