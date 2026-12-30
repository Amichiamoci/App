using System.Net;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.WebUtilities;

namespace Amichiamoci.Tests.Support;

public sealed record StaffApiRequest(string Method, string Route, IReadOnlyDictionary<string, string> Fields);

/// <summary>
/// A Staff API in memory, which follows https://github.com/Amichiamoci/Staff/blob/main/Api/README.md.
/// Like the real one, it refuses unknown fields, wrong sessions and changes to the people of another user.
/// </summary>
public sealed class FakeStaffApi : HttpMessageHandler
{
    public const string Url = "https://staff-api.invalid/base/";
    public const string Token = "application-token-only-for-servers";

    private static readonly string[] AccountRoutes = ["login", "register", "verify", "change_password", "recover_password", "reset_password"];

    /// <summary>The fields of each route. A question mark marks the optional ones.</summary>
    private static readonly Dictionary<string, string> Contract = new()
    {
        ["GET edition"] = "",
        ["GET leaderboard"] = "",
        ["GET tournaments"] = "",
        ["GET tournament_standings"] = "tournament_id",
        ["GET teams"] = "parish_id? tournament_id?",
        ["GET matches"] = "tournament_id? team_id?",
        ["GET parish_matches"] = "parish_id",
        ["GET today_matches"] = "parish_id",
        ["GET live_matches"] = "",
        ["GET events"] = "",
        ["GET my_data"] = "session",
        ["GET my_teams"] = "session",
        ["GET my_matches"] = "session",
        ["POST login"] = "email password? trusted_source? ipAddress?",
        ["POST register"] = "email password url_base",
        ["POST verify"] = "token ipAddress?",
        ["POST change_password"] = "email old_password new_password",
        ["POST recover_password"] = "email url_base",
        ["POST reset_password"] = "token new_password",
        ["POST save_person"] =
            "session id? firstName lastName birthDate birthPlace taxCode documentTypeId documentExpiry phone? documentUri?",
        ["POST save_participant"] = "session personId editionYear parishId shirtSize guardianId? certificateUri?",
        ["POST register_event"] = "session person_id event_id attendees? food_needs?"
    };

    private readonly Lock gate = new();
    private readonly List<StaffApiRequest> requests = [];
    private int sessions;

    /// <summary>Answers of the public routes, which tests can edit.</summary>
    public Dictionary<string, JsonNode> Public { get; } = Fixtures.PublicAnswers();

    /// <summary>Routes that fail, with the status and body to return.</summary>
    public Dictionary<string, (HttpStatusCode Status, string Body)> Failures { get; } = [];

    /// <summary>Adds unknown fields to every object of the answers, as a later version of the Staff Panel could do.</summary>
    public bool HasNewFields { get; init; }

    /// <summary>Two people who must never see each other's data.</summary>
    public FakeUser Ada { get; } = Fixtures.Ada();
    public FakeUser Bruno { get; } = Fixtures.Bruno();

    public List<FakeUser> Users { get; }

    /// <summary>Tokens of the links sent by email that are still valid.</summary>
    public Dictionary<string, FakeUser> Links { get; } = [];

    public FakeStaffApi() => Users = [Ada, Bruno];

    public StaffApiRequest[] Requests
    {
        get
        {
            lock (gate)
            {
                return [.. requests];
            }
        }
    }

    /// <summary>Requests that can change something, except for the logins.</summary>
    public StaffApiRequest[] Changes => [.. Requests.Where(request => request is { Method: "POST", Route: not "login" })];

    public int Count(string route) => Requests.Count(request => request.Route == route);

    public void Clear()
    {
        lock (gate)
        {
            requests.Clear();
        }
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage message, CancellationToken token)
    {
        var url = message.RequestUri!.AbsoluteUri;
        Assert.StartsWith(Url + "api/", url);
        var form = message.Method == HttpMethod.Post ? await message.Content!.ReadAsStringAsync(token) : message.RequestUri.Query;
        var fields = QueryHelpers.ParseQuery(form).ToDictionary(field => field.Key, field => field.Value.ToString());
        var request = new StaffApiRequest(message.Method.Method, message.RequestUri.Segments[^1], fields);
        lock (gate)
        {
            requests.Add(request);
            var (status, body) = message.Headers.TryGetValues("App-Bearer", out var bearer) && bearer.Single() == Token
                ? Answer(request)
                : Refuse(HttpStatusCode.Unauthorized);
            if (HasNewFields && status == HttpStatusCode.OK)
            {
                var answer = JsonNode.Parse(body)!;
                AddNewFields(answer);
                body = answer.ToJsonString();
            }
            return new(status) { Content = new StringContent(body) };
        }
    }

    private static void AddNewFields(JsonNode? node)
    {
        if (node is JsonArray items)
        {
            foreach (var item in items)
            {
                AddNewFields(item);
            }
        }
        else if (node is JsonObject record)
        {
            foreach (var (_, value) in record)
            {
                AddNewFields(value);
            }
            record["newText"] = "x";
            record["newEmpty"] = null;
            record["newList"] = new JsonArray(1, new JsonObject { ["id"] = "x" });
            // The app calculates properties with these names, which a new field could happen to use.
            foreach (var name in new[] { "name", "year", "icon", "tone", "hasCoordinates", "acceptsRegistrations", "maskedTaxCode" })
            {
                record.TryAdd(name, new JsonObject { ["id"] = "x" });
            }
        }
    }

    private (HttpStatusCode Status, string Body) Answer(StaffApiRequest request)
    {
        if (Failures.TryGetValue(request.Route, out var failure))
        {
            return failure;
        }
        if (!FollowsTheContract(request))
        {
            return Refuse(HttpStatusCode.BadRequest);
        }
        if (Public.TryGetValue(request.Route, out var answer))
        {
            return Accept(answer);
        }
        if (AccountRoutes.Contains(request.Route))
        {
            return ManageAccount(request.Route, request.Fields);
        }
        return Users.Find(user => user.Session is not null && user.Session == request.Fields["session"]) is { } user
            ? ManagePeople(user, request.Route, request.Fields)
            : Refuse(HttpStatusCode.Forbidden);
    }

    private static bool FollowsTheContract(StaffApiRequest request)
    {
        if (!Contract.TryGetValue($"{request.Method} {request.Route}", out var definition))
        {
            return false;
        }
        var fields = definition.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return fields.Where(field => !field.EndsWith('?')).All(request.Fields.ContainsKey)
            && request.Fields.Keys.All(field => fields.Contains(field) || fields.Contains(field + "?"));
    }

    private (HttpStatusCode Status, string Body) ManageAccount(string route, IReadOnlyDictionary<string, string> fields)
    {
        var user = fields.TryGetValue("email", out var email)
            ? Users.Find(user => user.Email == email.Trim().ToLowerInvariant())
            : Links.GetValueOrDefault(fields["token"]);
        switch (route)
        {
            case "login" when fields.ContainsKey("password") == fields.ContainsKey("trusted_source"):
                return Refuse(HttpStatusCode.BadRequest);
            case "login" when fields.ContainsKey("trusted_source"):
                return SignIn(user ?? AddUser(email!, "random"));
            case "login" when user is { Verified: true } && user.Password == fields["password"]:
                return SignIn(user);
            case "verify" when user is { Verified: false }:
                Links.Remove(fields["token"]);
                return SignIn(user);
            case "register" when user is not { Verified: true }:
                Links["registration-link"] = AddUser(email!, fields["password"]);
                return Acknowledge();
            case "recover_password" when user is { Verified: true }:
                Links["recovery-link"] = user;
                return Acknowledge();
            // Unknown and existing addresses receive the same answer.
            case "register" or "recover_password":
                return Acknowledge();
            case "reset_password" when user is not null:
                Links.Remove(fields["token"]);
                return ReplacePassword(user, fields["new_password"]);
            case "change_password" when user?.Password == fields["old_password"]:
                return ReplacePassword(user, fields["new_password"]);
            default:
                return Refuse(HttpStatusCode.Forbidden);
        }
    }

    private FakeUser AddUser(string email, string password)
    {
        var user = new FakeUser(email, password) { Verified = false };
        Users.RemoveAll(existing => existing.Email == email);
        Users.Add(user);
        return user;
    }

    private (HttpStatusCode Status, string Body) SignIn(FakeUser user)
    {
        user.Verified = true;
        // The plus sign reveals a session that is not encoded correctly.
        user.Session = $"session+{++sessions}+of+{user.Email.Split('@')[0]}";
        return Accept(new JsonObject { ["email"] = user.Email, ["session"] = user.Session, ["people"] = new JsonArray() });
    }

    private static (HttpStatusCode Status, string Body) ReplacePassword(FakeUser user, string password)
    {
        user.Password = password;
        user.Session = null;
        return Acknowledge();
    }

    private (HttpStatusCode Status, string Body) ManagePeople(FakeUser user, string route, IReadOnlyDictionary<string, string> fields)
    {
        JsonObject? Find(string field) => user.People.Find(person => $"{person["id"]}" == fields.GetValueOrDefault(field));
        switch (route)
        {
            case "my_data":
                return Accept(new JsonObject { ["people"] = new JsonArray([.. user.People.Select(person => person.DeepClone())]) });
            case "my_teams":
                return Accept(user.Teams);
            case "my_matches":
                return Accept(user.Matches);
            case "save_person" when !fields.ContainsKey("id") && fields.ContainsKey("documentUri"):
                var added = Fixtures.Person(900 + user.People.Count, "", "", "", user.Email);
                user.People.Add(added);
                return SavePerson(added, fields);
            case "save_person" when Find("id") is { } person && $"{person["taxCode"]}" == fields["taxCode"]:
                return SavePerson(person, fields);
            case "save_participant" when Find("personId") is { } person
                && Public["edition"]["participantsOpen"]!.GetValue<bool>()
                && (!fields.ContainsKey("guardianId") || $"{Find("guardianId")?["email"]}" == user.Email):
                person["participation"] = new JsonObject
                {
                    ["personId"] = person["id"]!.GetValue<int>(),
                    ["editionYear"] = int.Parse(fields["editionYear"]),
                    ["parishId"] = int.Parse(fields["parishId"]),
                    ["shirtSize"] = fields["shirtSize"],
                    ["guardianId"] = fields.TryGetValue("guardianId", out var guardian) ? int.Parse(guardian) : null,
                    ["hasCertificate"] = fields.ContainsKey("certificateUri")
                };
                return Accept(person["participation"]!);
            case "register_event" when Find("person_id") is not null:
                return Accept(new JsonObject { ["registered"] = true });
            default:
                return Refuse(HttpStatusCode.Forbidden);
        }
    }

    private static (HttpStatusCode Status, string Body) SavePerson(JsonObject person, IReadOnlyDictionary<string, string> fields)
    {
        foreach (var name in new[] { "firstName", "lastName", "birthDate", "birthPlace", "taxCode", "documentExpiry", "phone" })
        {
            if (fields.TryGetValue(name, out var value))
            {
                person[name] = value;
            }
        }
        person["documentTypeId"] = int.Parse(fields["documentTypeId"]);
        person["hasDocument"] = person["hasDocument"]!.GetValue<bool>() || fields.ContainsKey("documentUri");
        return Accept(person);
    }

    private static (HttpStatusCode Status, string Body) Acknowledge() => Accept(new JsonObject { ["ok"] = true });

    private static (HttpStatusCode Status, string Body) Accept(JsonNode answer) => (HttpStatusCode.OK, answer.ToJsonString());

    private static (HttpStatusCode Status, string Body) Refuse(HttpStatusCode status) => (status, """{"error":"upstream detail"}""");
}
