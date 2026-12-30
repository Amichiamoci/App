using System.ComponentModel.DataAnnotations;
using Amichiamoci.App.Configuration;
using Amichiamoci.App.Services;
using Microsoft.Extensions.Options;

namespace Amichiamoci.App.Models;

public sealed class PersonForm
{
    [Display(Name = "Nome")]
    [Required(ErrorMessage = "Inserisci il nome.")]
    [StringLength(120, ErrorMessage = "Usa al massimo 120 caratteri.")]
    public string? FirstName { get; init; }

    [Display(Name = "Cognome")]
    [Required(ErrorMessage = "Inserisci il cognome.")]
    [StringLength(120, ErrorMessage = "Usa al massimo 120 caratteri.")]
    public string? LastName { get; init; }

    [Display(Name = "Codice fiscale")]
    [StringLength(16, MinimumLength = 16, ErrorMessage = "Il codice fiscale deve contenere 16 caratteri.")]
    [RegularExpression("[A-Za-z]{6}[A-Za-z0-9]{2}[A-Za-z][A-Za-z0-9]{2}[A-Za-z][A-Za-z0-9]{3}[A-Za-z]", ErrorMessage = "Codice fiscale non valido.")]
    public string? TaxCode { get; init; }

    [Display(Name = "Telefono (facoltativo)")]
    [DataType(DataType.PhoneNumber)]
    [StringLength(16, ErrorMessage = "Numero di telefono troppo lungo.")]
    public string? Phone { get; init; }

    [Display(Name = "Tipo di documento")]
    [Required(ErrorMessage = "Indica il tipo di documento.")]
    public int? DocumentTypeId { get; init; }

    [Display(Name = "Scadenza del documento")]
    [DataType(DataType.Date)]
    [Required(ErrorMessage = "Indica la scadenza del documento.")]
    public DateOnly? DocumentExpiry { get; init; }

    [Display(Name = "Documento di identità")]
    [Attachments]
    public List<IFormFile> Files { get; init; } = [];

    /// <summary>Asked only for a new person. The Staff API has no field to record it.</summary>
    [UIHint(nameof(PrivacyNotice))]
    public bool PrivacyRead { get; init; }
}

public sealed class ParticipationForm
{
    [Display(Name = "Parrocchia")]
    [Required(ErrorMessage = "Seleziona una parrocchia.")]
    public int? ParishId { get; init; }

    [Display(Name = "Taglia della maglietta")]
    [Required(ErrorMessage = "Seleziona una taglia.")]
    public string? ShirtSize { get; init; }

    [Display(Name = "Tutore (facoltativo)")]
    public int? GuardianId { get; init; }

    [Display(Name = "Certificato medico (facoltativo)")]
    [Attachments]
    public List<IFormFile> Files { get; init; } = [];

    /// <summary>Asked only for a new registration. The Staff API has no field to record it.</summary>
    [UIHint(nameof(PrivacyNotice))]
    public bool PrivacyRead { get; init; }
}

public sealed class EventSignupForm
{
    [Display(Name = "Persona di riferimento")]
    [Required(ErrorMessage = "Seleziona una persona.")]
    public int? PersonId { get; init; }

    [Display(Name = "Numero di partecipanti")]
    [Required(ErrorMessage = "Indica il numero di partecipanti.")]
    [Range(1, 1000, ErrorMessage = "Indica un numero di partecipanti da 1 a 1000.")]
    public int? Attendees { get; init; } = 1;

    [Display(Name = "Allergie o esigenze alimentari (facoltativo)")]
    [StringLength(2000, ErrorMessage = "Usa al massimo 2000 caratteri.")]
    public string? FoodNeeds { get; init; }
}

/// <summary>The acknowledgement drawn by Views/Shared/EditorTemplates/PrivacyNotice.cshtml.</summary>
public static class PrivacyNotice
{
    public const string Missing = "Conferma di aver letto l’informativa sulla privacy.";
}

/// <summary>Checks the files of a form and selects Views/Shared/EditorTemplates/Attachments.cshtml to choose them.</summary>
public sealed class AttachmentsAttribute() : DataTypeAttribute("Attachments")
{
    protected override ValidationResult? IsValid(object? value, ValidationContext context)
    {
        var limits = context.GetRequiredService<IOptions<UploadConfiguration>>().Value;
        return value is List<IFormFile> files && UploadedDocument.Validate(files, limits) is { } error
            ? new(error)
            : ValidationResult.Success;
    }
}
