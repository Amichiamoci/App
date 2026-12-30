using Amichiamoci.App.Configuration;
using Amichiamoci.App.Models;
using Amichiamoci.App.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sidio.Sitemap.AspNetCore;

namespace Amichiamoci.App.Controllers;

/// <summary>Side events such as dinners, with their signup form.</summary>
public sealed class EventsController(IApiClient api) : Controller
{
    [HttpGet("/eventi")]
    [SitemapInclude]
    [PublicPage("Cene, serate e altri eventi di Amichiamoci, con date, luoghi e modalità di partecipazione.")]
    public async Task<IActionResult> Index(CancellationToken token) =>
        View(await api.Events(token));

    [Authorize]
    [HttpGet("/eventi/{id:int:min(1)}/partecipa")]
    public async Task<IActionResult> Signup(int id, CancellationToken token) =>
        await Load(id, new(), token) is { } model ? View(model) : NotFound();

    [Authorize]
    [HttpPost("/eventi/{id:int:min(1)}/partecipa")]
    public async Task<IActionResult> Signup(
        int id,
        [Bind(Prefix = "Form")] EventSignupForm form,
        CancellationToken token)
    {
        if (await Load(id, form, token) is not { } model)
        {
            return NotFound();
        }
        if (!model.Event.AcceptsRegistrations)
        {
            ModelState.AddModelError("", "Le iscrizioni a questo evento sono chiuse.");
        }
        if (form.PersonId is { } person && !model.People.Any(p => p.Id == person))
        {
            ModelState.AddModelError("Form.PersonId", "Seleziona una persona tra quelle disponibili.");
        }
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var foodNeeds = model.Event.AsksFoodNeeds && !string.IsNullOrWhiteSpace(form.FoodNeeds)
            ? form.FoodNeeds.Trim()
            : null;
        try
        {
            var signup = new EventSignup(id, form.PersonId!.Value, form.Attendees!.Value, foodNeeds);
            await api.RegisterEvent(this.CurrentUser!.Session, signup, token);
        }
        catch (ApiException error)
        {
            ModelState.AddModelError("", error.Rejected
                ? "Iscrizione rifiutata. Verifica i dati o contatta gli organizzatori."
                : "Non sappiamo se l’iscrizione è stata registrata. Puoi inviarla di nuovo: sostituirà la precedente.");
            return View(model);
        }
        return this.RedirectWithNotice($"Partecipazione a «{model.Event.Name}» registrata.", nameof(Index));
    }

    private async Task<EventSignupPage?> Load(int id, EventSignupForm form, CancellationToken token)
    {
        var events = api.Events(token, fresh: true);
        var people = api.MyPeople(this.CurrentUser!.Session, token);
        await Task.WhenAll(events, people);
        return (await events).FirstOrDefault(item => item.Id == id) is { } scheduled
            ? new(scheduled, await people, form)
            : null;
    }
}
