namespace Amichiamoci.App.Models;

/// <summary>A profile that the signed-in user owns or looks after as a guardian.</summary>
public sealed record Person(
    int Id,
    string FirstName,
    string LastName,
    DateOnly BirthDate,
    string BirthPlace,
    string? Email,
    string? Phone,
    string TaxCode,
    int DocumentTypeId,
    DateOnly? DocumentExpiry,
    bool HasDocument,
    Participation? Participation = null
)
{
    public string Name => $"{FirstName} {LastName}";

    /// <summary>The beginning of the tax code, enough to recognize it without revealing the birth date and place.</summary>
    public string MaskedTaxCode => string.Concat(TaxCode.Take(6)) + "******";

    /// <summary>The Staff API accepts as guardian only another profile registered directly with the user's own address.</summary>
    public bool CanBeGuardianOf(Person person, string userEmail) =>
        Id != person.Id && string.Equals(Email?.Trim(), userEmail.Trim(), StringComparison.OrdinalIgnoreCase);
}

/// <summary>A registration for the current edition.</summary>
public sealed record Participation(
    int PersonId,
    int EditionYear,
    int ParishId,
    string ShirtSize,
    int? GuardianId,
    bool HasCertificate
);

public sealed record ManagedPeople(Person[] People);

/// <summary>Fields sent to create a profile, or to update it when the ID is set. The Staff API keeps omitted optional values.</summary>
public sealed record PersonUpdate(
    int? Id,
    string FirstName,
    string LastName,
    DateOnly BirthDate,
    string BirthPlace,
    string TaxCode,
    int DocumentTypeId,
    DateOnly DocumentExpiry,
    string? Phone,
    string? DocumentUri = null
);

/// <summary>Fields sent to create or update a registration. The Staff API keeps omitted optional values.</summary>
public sealed record ParticipantUpdate(
    int PersonId,
    int EditionYear,
    int ParishId,
    string ShirtSize,
    int? GuardianId,
    string? CertificateUri = null
);
