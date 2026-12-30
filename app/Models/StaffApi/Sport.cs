using System.Text.Json.Serialization;

namespace Amichiamoci.App.Models;

/// <summary>The kind of sport, with the names used by the Staff API.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<SportArea>))]
public enum SportArea
{
    [JsonStringEnumMemberName("Calcio")]
    Football,

    [JsonStringEnumMemberName("Pallavolo")]
    Volleyball,

    [JsonStringEnumMemberName("Basket")]
    Basketball
}

public sealed record Sport(int Id, string Name, SportArea Area)
{
    /// <summary>An icon from https://tabler.io/icons.</summary>
    public string Icon => Style.Icon;

    /// <summary>A color class from site.scss.</summary>
    public string Tone => Style.Tone;

    private (string Icon, string Tone) Style => Area switch
    {
        SportArea.Football => ("ti-ball-football", "tone-green"),
        SportArea.Volleyball => ("ti-ball-volleyball", "tone-azure"),
        SportArea.Basketball => ("ti-ball-basketball", "tone-orange"),
        _ => throw new InvalidOperationException($"Unknown sport area {Area}.")
    };
}
