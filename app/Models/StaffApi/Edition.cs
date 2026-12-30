namespace Amichiamoci.App.Models;

public sealed record Edition(int Year, string? Motto);
public sealed record Parish(int Id, string Name);
public sealed record DocumentType(int Id, string Label);

public sealed record Venue(int Id, string Name, string? Address, double? Latitude, double? Longitude)
{
    public bool HasCoordinates => Latitude is >= -90 and <= 90 && Longitude is >= -180 and <= 180;
}

/// <summary>Roots where the Staff API accepts uploaded documents.</summary>
public sealed record Storage(string Preferred, string[] Sources);

/// <summary>The current edition, which may not exist yet, with its registration status and options.</summary>
public sealed record EditionStatus(
    Edition? Edition,
    bool ParticipantsOpen,
    Parish[] Parishes,
    DocumentType[] DocumentTypes,
    string[] ShirtSizes,
    Venue[] Fields,
    Storage Storage
)
{
    public int? Year => Edition?.Year;
    public string? Motto => Edition?.Motto;

    /// <summary>Registrations need both the Staff API setting and a configured edition.</summary>
    public bool AcceptsRegistrations => ParticipantsOpen && Edition is not null;
}
