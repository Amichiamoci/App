using System.Text.Json.Nodes;

namespace Amichiamoci.Tests.Support;

/// <summary>Invented data in the format of the Staff API.</summary>
public static class Fixtures
{
    private const string Volleyball = """{"id":2,"name":"Pallavolo mista","area":"Pallavolo"}""";

    /// <summary>Ada also looks after Leo, a child without an email address.</summary>
    public static FakeUser Ada() => new("ada@example.invalid", "segreta+di&Ada=1")
    {
        People =
        [
            Person(101, "Ada", "Prova", "TSTTST00B29H501K", "ada@example.invalid", "+39 333 0000101"),
            Person(103, "Leo", "Prova", "PRVLEO15C10H501S", null, null)
        ],
        Teams = Json($$"""[{"teamId":20,"teamName":"Aquile","sportId":2,"sport":{{Volleyball}},"parishId":12}]""").AsArray(),
        Matches = [Match(61, "Aquile di Ada", "Falchi", "2026-06-20")],
        Secrets = ["ada@example.invalid", "Ada Prova", "Leo Prova", "TSTTST", "PRVLEO", "0000101", "Aquile di Ada"]
    };

    public static FakeUser Bruno() => new("bruno@example.invalid", "segreta+di&Bruno=2")
    {
        People = [Person(202, "Bruno", "Verdi", "VRDBRN90A01H501U", "bruno@example.invalid", "+39 333 0000202")],
        Teams = Json($$"""[{"teamId":22,"teamName":"Gabbiani","sportId":2,"sport":{{Volleyball}},"parishId":12}]""").AsArray(),
        Matches = [Match(62, "Gabbiani di Bruno", "Falchi", "2026-06-21")],
        Secrets = ["bruno@example.invalid", "Bruno Verdi", "VRDBRN", "0000202", "Gabbiani di Bruno"]
    };

    public static JsonObject Person(int id, string firstName, string lastName, string taxCode, string? email, string? phone = null) => new()
    {
        ["id"] = id,
        ["firstName"] = firstName,
        ["lastName"] = lastName,
        ["birthDate"] = "2000-02-29",
        ["birthPlace"] = "Roma",
        ["email"] = email,
        ["phone"] = phone,
        ["taxCode"] = taxCode,
        ["documentTypeId"] = 1,
        ["documentExpiry"] = "2020-01-01",
        ["hasDocument"] = firstName != "",
        ["participation"] = null
    };

    /// <summary>A match without a date still has to be scheduled.</summary>
    public static JsonNode Match(int id, string home, string away, string? date) => Json($$"""
        {"id":{{id}},"tournamentId":5,"date":{{Text(date)}},"time":{{Text(date is null ? null : "17:30:00")}},"fieldId":3,
         "field":{"id":3,"name":"Campo Uno","address":null,"latitude":null,"longitude":null},"forfeitWinnerTeamId":null,
         "homeTeam":{"id":{{id - 41}},"name":"{{home}}","sport":{{Volleyball}}},"awayTeam":{"id":30,"name":"{{away}}","sport":{{Volleyball}}},
         "scores":[]}
        """);

    public static Dictionary<string, JsonNode> PublicAnswers()
    {
        var played = Match(61, "Aquile", "Falchi", "2026-06-20");
        played["scores"] = Json("""[{"home":"25","away":"18"},{"home":"25","away":"22"}]""");
        var awarded = Match(63, "Gabbiani", "Falchi", null);
        awarded["forfeitWinnerTeamId"] = 30;
        return new()
        {
            ["edition"] = Json("""
                {"edition":{"year":2026,"motto":"Motto di prova"},"participantsOpen":true,
                 "parishes":[{"id":12,"name":"San Test"},{"id":13,"name":"Santa Prova"}],
                 "documentTypes":[{"id":1,"label":"Carta d'Identità"},{"id":2,"label":"Passaporto"}],"shirtSizes":["S","M"],
                 "fields":[{"id":3,"name":"Campo Uno","address":"Via Prova 1","latitude":43.5,"longitude":10.3},
                           {"id":4,"name":"Campo Due","address":null,"latitude":null,"longitude":null}],
                 "storage":{"sources":["app:///","drive:///"],"preferred":"drive:///"}}
                """),
            ["leaderboard"] = Json("""
                [{"parishId":13,"parishName":"Santa Prova","points":18,"rankPosition":1},
                 {"parishId":12,"parishName":"San Test","points":null,"rankPosition":2}]
                """),
            ["tournaments"] = Json($$"""
                [{"id":5,"name":"Torneo Test","sportId":2,"sport":{{Volleyball}},"type":"Italiana (girone)",
                  "teamCount":3,"matchCount":2,"matchesWithResults":1}]
                """),
            ["tournament_standings"] = Json($$"""
                [{"teamId":20,"teamName":"Aquile","parishId":12,"sportId":2,"sport":{{Volleyball}},
                  "points":3,"matchesRemaining":0,"matchesPlanned":1}]
                """),
            ["teams"] = Json($$"""[{"teamId":20,"teamName":"Aquile","sportId":2,"sport":{{Volleyball}},"parishId":12}]"""),
            ["matches"] = new JsonArray(played, awarded),
            ["parish_matches"] = new JsonArray(Match(62, "Aquile", "Gabbiani", "2026-06-21")),
            ["today_matches"] = new JsonArray(),
            ["live_matches"] = new JsonArray(),
            ["events"] = Json("""
                [{"id":2,"name":"Cena","edition_year":2026,"parish":12,"place":"Oratorio","starts_at":"2026-07-01 20:00:00",
                  "description":"**Menu** a sorpresa","registration":1,"registration_label":"Segnala partecipazione","show_food_needs":1},
                 {"id":3,"name":"Concerto","edition_year":2026,"parish":12,"place":"Piazza","starts_at":"2026-06-01 21:00:00",
                  "description":null,"registration":0,"registration_label":"Segnala partecipazione","show_food_needs":0}]
                """)
        };
    }

    public static JsonNode Json(string text) => JsonNode.Parse(text)!;

    private static string Text(string? value) => value is null ? "null" : $"\"{value}\"";
}
