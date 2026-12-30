using Amichiamoci.App.Models;
using Amichiamoci.App.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Amichiamoci.App.Controllers;

/// <summary>Profiles managed by the signed-in user and their registration for the current edition.</summary>
[Authorize]
public sealed class RegistrationController(RegistrationService registration) : Controller
{
    private string Session => this.CurrentUser!.Session;

    [HttpGet("/iscrizioni")]
    public async Task<IActionResult> Index(CancellationToken token) =>
        View(await registration.Read(Session, token));

    [HttpGet("/iscrizioni/persona/{id:int?}")]
    public async Task<IActionResult> EditPerson([FromRoute] int? id, CancellationToken token)
    {
        var state = await registration.Read(Session, token);
        var person = FindPerson(state, id);
        if (id.HasValue && person is null)
        {
            return NotFound();
        }

        var form = new PersonForm
        {
            FirstName = person?.FirstName,
            LastName = person?.LastName,
            Phone = person?.Phone,
            DocumentTypeId = person?.DocumentTypeId,
            DocumentExpiry = person?.DocumentExpiry
        };
        return View(new PersonPage(state.Edition, person, form));
    }

    [HttpPost("/iscrizioni/persona/{id:int?}")]
    public async Task<IActionResult> EditPerson(
        [FromRoute] int? id,
        [Bind(Prefix = "Form")] PersonForm form,
        CancellationToken token)
    {
        var state = await registration.Read(Session, token);
        var person = FindPerson(state, id);
        if (id.HasValue && person is null)
        {
            return NotFound();
        }

        // The Staff API fixes the identity of an existing profile, so ignore submitted values.
        var identity = person is null
            ? DecodedTaxCode.Parse(form.TaxCode, DateOnly.FromDateTime(DateTime.Today))
            : new(person.TaxCode, person.BirthDate, person.BirthPlace);
        if (identity is null && ModelState["Form.TaxCode"] is not { Errors.Count: > 0 })
        {
            ModelState.AddModelError("Form.TaxCode", "Codice fiscale non valido. Controlla di averlo scritto correttamente.");
        }
        if (form.DocumentTypeId is { } type && !state.Edition.DocumentTypes.Any(t => t.Id == type))
        {
            ModelState.AddModelError("Form.DocumentTypeId", "Indica un tipo di documento disponibile.");
        }
        if (person is null && form.Files.Count == 0)
        {
            ModelState.AddModelError("Form.Files", "Allega il documento.");
        }
        if (person is null && !form.PrivacyRead)
        {
            ModelState.AddModelError("Form.PrivacyRead", PrivacyNotice.Missing);
        }

        var page = new PersonPage(state.Edition, person, form);
        if (identity is null || !ModelState.IsValid)
        {
            return View(page);
        }

        var update = new PersonUpdate(
            person?.Id,
            form.FirstName!.Trim(),
            form.LastName!.Trim(),
            identity.BirthDate,
            identity.BirthPlace,
            identity.Value,
            form.DocumentTypeId!.Value,
            form.DocumentExpiry!.Value,
            string.IsNullOrWhiteSpace(form.Phone) ? null : form.Phone.Trim());
        return await Save(() => registration.SavePerson(Session, state.Edition.Storage, update, form.Files, token))
            ? this.RedirectWithNotice("Dati anagrafici salvati.", nameof(Index))
            : View(page);
    }

    [HttpGet("/iscrizioni/iscrivi/{id:int}")]
    public async Task<IActionResult> Participate([FromRoute] int id, CancellationToken token)
    {
        var state = await registration.Read(Session, token);
        if (FindPerson(state, id) is not { } person)
        {
            return NotFound();
        }

        var form = new ParticipationForm
        {
            ParishId = person.Participation?.ParishId,
            ShirtSize = person.Participation?.ShirtSize,
            GuardianId = person.Participation?.GuardianId
        };
        return View(BuildParticipation(state, person, form));
    }

    [HttpPost("/iscrizioni/iscrivi/{id:int}")]
    public async Task<IActionResult> Participate(
        [FromRoute] int id,
        [Bind(Prefix = "Form")] ParticipationForm form,
        CancellationToken token)
    {
        var state = await registration.Read(Session, token);
        if (FindPerson(state, id) is not { } person)
        {
            return NotFound();
        }

        var page = BuildParticipation(state, person, form);
        if (!state.Edition.AcceptsRegistrations)
        {
            ModelState.AddModelError("", "Le iscrizioni sono chiuse.");
        }
        if (form.ParishId is { } parish && !state.Edition.Parishes.Any(p => p.Id == parish))
        {
            ModelState.AddModelError("Form.ParishId", "Seleziona una parrocchia disponibile.");
        }
        if (form.ShirtSize is { } size && !state.Edition.ShirtSizes.Contains(size))
        {
            ModelState.AddModelError("Form.ShirtSize", "Seleziona una taglia disponibile.");
        }

        // Omitting an unchanged guardian keeps the one recorded by the Staff API, even if the user could not choose it again.
        var guardian = form.GuardianId == person.Participation?.GuardianId ? null : form.GuardianId;
        if (guardian is not null && !page.Guardians.Any(g => g.Id == guardian))
        {
            ModelState.AddModelError("Form.GuardianId", "Seleziona un tutore tra i profili disponibili.");
        }
        if (person.Participation is null && !form.PrivacyRead)
        {
            ModelState.AddModelError("Form.PrivacyRead", PrivacyNotice.Missing);
        }
        if (!ModelState.IsValid)
        {
            return View(page);
        }

        var update = new ParticipantUpdate(
            person.Id,
            state.Edition.Year!.Value,
            form.ParishId!.Value,
            form.ShirtSize!,
            guardian);
        return await Save(() => registration.SaveParticipant(Session, state.Edition.Storage, update, form.Files, token))
            ? this.RedirectWithNotice($"Iscrizione di {person.Name} salvata.", nameof(Index))
            : View(page);
    }

    /// <summary>Only profiles returned for this session can be opened, whatever ID the browser requests.</summary>
    private static Person? FindPerson(RegistrationState state, int? id) =>
        state.People.FirstOrDefault(person => person.Id == id);

    private ParticipationPage BuildParticipation(RegistrationState state, Person person, ParticipationForm form) =>
        new(state.Edition, person, [.. state.People.Where(p => p.CanBeGuardianOf(person, this.CurrentUser!.Email))], form);

    private async Task<bool> Save(Func<Task> operation)
    {
        try
        {
            await operation();
            return true;
        }
        catch (StorageException error)
        {
            ModelState.AddModelError("", error.InvalidFiles
                ? "Non è stato possibile leggere gli allegati. Verifica che i file non siano danneggiati o protetti da password."
                : "Non è stato possibile caricare gli allegati. Riprova tra poco.");
        }
        catch (ApiException error)
        {
            ModelState.AddModelError("", error.Rejected
                ? "Modifica rifiutata. Verifica i dati o contatta gli organizzatori."
                : "Esito della modifica incerto. Controlla i dati aggiornati prima di riprovare.");
        }
        return false;
    }
}
