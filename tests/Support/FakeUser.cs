using System.Text.Json.Nodes;

namespace Amichiamoci.Tests.Support;

/// <summary>An account of the fake Staff API, with the people that it manages and their matches.</summary>
public sealed class FakeUser(string email, string password)
{
    public string Email { get; } = email;
    public string Password { get; set; } = password;

    /// <summary>The current session, or null before the first login and after a revocation.</summary>
    public string? Session { get; set; }

    /// <summary>False until the user opens the link received by email.</summary>
    public bool Verified { get; set; } = true;

    public List<JsonObject> People { get; init; } = [];
    public JsonArray Teams { get; init; } = [];
    public JsonArray Matches { get; init; } = [];

    /// <summary>Values that only this user may ever see.</summary>
    public string[] Secrets { get; init; } = [];
}
