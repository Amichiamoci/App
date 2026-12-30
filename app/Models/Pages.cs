using Microsoft.AspNetCore.Authentication;

namespace Amichiamoci.App.Models;

/// <summary>Fixtures together with the tournaments that give them a name.</summary>
public sealed record MatchList(Match[] Matches, Tournament[] Tournaments)
{
    public string? TournamentName(Match match) =>
        Tournaments.FirstOrDefault(tournament => tournament.Id == match.TournamentId)?.Name;
}

/// <summary>Home page content. Personal matches are missing for guests and when the Staff API cannot provide them.</summary>
public sealed record HomePage(
    EditionStatus Edition,
    MatchList Live,
    MatchList? Personal,
    bool SignedIn,
    bool CompactBanner
);

public sealed record MatchesPage(
    EditionStatus Edition,
    MatchFilter Filter,
    MatchList List,
    TeamEntry[] MyTeams,
    DateOnly Today
);

public sealed record RankingsPage(ParishRank[] Parishes, Tournament[] Tournaments);
public sealed record TournamentPage(Tournament Tournament, TeamRank[] Standings, TeamEntry[] Teams, MatchList Matches);
public sealed record ParishPage(Parish Parish, TeamEntry[] Teams, MatchList Today);

public sealed record LoginPage(
    LoginForm Form,
    string? CaptchaSiteKey,
    AuthenticationScheme[] Providers
);

/// <summary>Current edition and managed profiles, read again before every registration change.</summary>
public sealed record RegistrationState(EditionStatus Edition, Person[] People);

public sealed record PersonPage(EditionStatus Edition, Person? Person, PersonForm Form)
{
    public string Title => Person is null ? "Aggiungi persona" : "Modifica anagrafica";

    /// <summary>Age according to the registered tax code, or null when the code is not valid.</summary>
    public int? Age
    {
        get
        {
            var today = DateOnly.FromDateTime(DateTime.Today);
            return DecodedTaxCode.Parse(Person?.TaxCode, today)?.AgeOn(today);
        }
    }
}

public sealed record ParticipationPage(
    EditionStatus Edition,
    Person Person,
    Person[] Guardians,
    ParticipationForm Form
)
{
    public string Title => Person.Participation is null ? "Iscrivi" : "Modifica iscrizione";
}

public sealed record EventSignupPage(ScheduledEvent Event, Person[] People, EventSignupForm Form);
