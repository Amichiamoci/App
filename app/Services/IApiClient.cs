using Amichiamoci.App.Models;

namespace Amichiamoci.App.Services;

/// <summary>
/// Staff API, documented at https://github.com/Amichiamoci/Staff/blob/main/Api/README.md.
/// Every method throws <see cref="ApiException"/> when the Staff API refuses the request or cannot answer it.
/// </summary>
public interface IApiClient
{
    // Accounts. The Staff Panel stores the credentials and sends every email.
    Task<StaffApiLogin> LoginWithPassword(string email, string password, string? clientIp, CancellationToken token);
    /// <summary>Signs in an address that an external provider has already verified.</summary>
    Task<StaffApiLogin> LoginWithOpenId(string email, string? clientIp, CancellationToken token);
    Task Register(string email, string password, string linkUrl, CancellationToken token);
    Task<StaffApiLogin> Verify(string registrationToken, string? clientIp, CancellationToken token);
    Task RecoverPassword(string email, string linkUrl, CancellationToken token);
    Task ResetPassword(string recoveryToken, string newPassword, CancellationToken token);
    Task ChangePassword(string email, string oldPassword, string newPassword, CancellationToken token);

    // Public event information, which can be slightly out of date when the cache is on.
    // Ask for a fresh copy before changing something that depends on it.
    Task<EditionStatus> Edition(CancellationToken token, bool fresh = false);
    Task<ParishRank[]> Leaderboard(CancellationToken token);
    Task<Tournament[]> Tournaments(CancellationToken token);
    Task<TeamRank[]> Standings(int tournament, CancellationToken token);
    Task<TeamEntry[]> Teams(int? parish, int? tournament, CancellationToken token);
    Task<Match[]> Matches(int? tournament, int? team, CancellationToken token);
    Task<Match[]> ParishMatches(int parish, CancellationToken token);
    Task<Match[]> TodayMatches(int parish, CancellationToken token);
    Task<Match[]> LiveMatches(CancellationToken token);
    Task<ScheduledEvent[]> Events(CancellationToken token, bool fresh = false);

    // Information about the people managed by the signed-in user.
    Task<Person[]> MyPeople(string session, CancellationToken token);
    Task<TeamEntry[]> MyTeams(string session, CancellationToken token);
    Task<Match[]> MyMatches(string session, CancellationToken token);
    Task<Person> SavePerson(string session, PersonUpdate person, CancellationToken token);
    Task<Participation> SaveParticipant(string session, ParticipantUpdate participant, CancellationToken token);
    Task RegisterEvent(string session, EventSignup signup, CancellationToken token);
}
