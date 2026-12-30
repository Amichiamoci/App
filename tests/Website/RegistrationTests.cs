using System.Net;

namespace Amichiamoci.Tests.Website;

/// <summary>A signed-in user fills in the forms about the people they manage.</summary>
public sealed class RegistrationTests : IDisposable
{
    private static readonly Attachment[] Photos = [new("fronte.jpg", "1"), new("retro.jpg", "2")];

    private readonly FakeStaffApi staffApi = new();
    private readonly AppInstance app;
    private readonly Browser browser;

    public RegistrationTests() => browser = new(app = new(staffApi));

    public void Dispose() => app.Dispose();

    private async Task<Page> Open(string address)
    {
        await browser.Login(staffApi.Ada);
        return await browser.Open(address);
    }

    [Fact]
    public async Task ANewPersonIsAddedAndThenRegistered()
    {
        var page = await (await Open("/iscrizioni")).Follow("Aggiungi persona");
        page = await page.Submit("Salva anagrafica",
            ("Nome", " Eva "), ("Cognome", "Prova"), ("Codice fiscale", "prvnva85e45h501t"), ("Tipo di documento", "Passaporto"),
            ("Scadenza del documento", "2035-01-31"), ("Documento di identità", Photos), ("Ho letto l’informativa sulla privacy", true));
        Assert.Equal(("/iscrizioni", "Dati anagrafici salvati."), (page.Address, page.Notice));

        var upload = Assert.Single(app.Files.Uploads);
        Assert.Equal(["1", "2"], upload.Files.Select(file => file.Contents));
        var person = staffApi.Ada.People[^1];
        // The birth date and place come from the tax code.
        Assert.Equal(
            ("Eva", "PRVNVA85E45H501T", "1985-05-05", "Roma", 2),
            ($"{person["firstName"]}", $"{person["taxCode"]}", $"{person["birthDate"]}", $"{person["birthPlace"]}", person["documentTypeId"]!.GetValue<int>()));

        page = await (await page.Follow("Iscrivi · Eva Prova")).Submit("Salva iscrizione",
            ("Parrocchia", "Santa Prova"), ("Taglia della maglietta", "S"), ("Tutore (facoltativo)", "Ada Prova"),
            ("Certificato medico (facoltativo)", new Attachment[] { new("certificato.docx", "3") }),
            ("Ho letto l’informativa sulla privacy", true));
        Assert.Equal("Iscrizione di Eva Prova salvata.", page.Notice);
        Assert.Contains("Iscrizione presente · Santa Prova · Taglia S Certificato medico: presente", page.Text);
        Assert.Equal("101", staffApi.Changes[^1].Fields["guardianId"]);
        Assert.EndsWith(".docx", staffApi.Changes[^1].Fields["certificateUri"]);
        // The notice appears once.
        Assert.Empty((await browser.Open("/iscrizioni")).Notice);
    }

    [Fact]
    public async Task MissingDataIsExplainedNextToEachField()
    {
        var page = await (await Open("/iscrizioni/persona")).Submit("Salva anagrafica", ("Codice fiscale", "PRVNVA85E45H501X"));
        Assert.Equal(
            [
                "Inserisci il nome.", "Inserisci il cognome.", "Codice fiscale non valido. Controlla di averlo scritto correttamente.",
                "Indica il tipo di documento.", "Indica la scadenza del documento.", "Allega il documento.",
                "Conferma di aver letto l’informativa sulla privacy."
            ],
            page.Errors);
        // What the user wrote stays in the form.
        Assert.Equal("PRVNVA85E45H501X", page.Field("Codice fiscale").GetAttribute("value"));

        page = await (await browser.Open("/iscrizioni/iscrivi/101")).Submit("Salva iscrizione");
        Assert.Equal(
            ["Seleziona una parrocchia.", "Seleziona una taglia.", "Conferma di aver letto l’informativa sulla privacy."],
            page.Errors);
        Assert.Empty(staffApi.Changes);
        Assert.Empty(app.Files.Uploads);
    }

    [Fact]
    public async Task AnExistingPersonKeepsTheRegisteredIdentityAndDocument()
    {
        var page = await Open("/iscrizioni/persona/101");
        Assert.Contains("Codice fiscale: TSTTST****** Età:", page.Text);
        Assert.Equal(("Ada", "2020-01-01"), (page.Field("Nome").GetAttribute("value"), page.Field("Scadenza del documento").GetAttribute("value")));
        Assert.False(page.Field("Documento di identità").HasAttribute("required"));

        page = await page.Submit("Salva anagrafica", ("Cognome", "Nuova"), ("Scadenza del documento", "2030-04-05"));
        Assert.Equal("Dati anagrafici salvati.", page.Notice);
        Assert.Contains("Ada Nuova", page.Text);
        var fields = Assert.Single(staffApi.Changes).Fields;
        Assert.Equal(("101", "TSTTST00B29H501K", "2030-04-05"), (fields["id"], fields["taxCode"], fields["documentExpiry"]));
        Assert.DoesNotContain("documentUri", fields.Keys);
    }

    [Fact]
    public async Task AnInvalidRegisteredTaxCodeIsReported()
    {
        staffApi.Ada.People[0]["taxCode"] = "TSTTST00B29H501A";
        var page = await Open("/iscrizioni/persona/101");
        Assert.Contains("Il codice fiscale registrato non è valido.", page.Text);
        Assert.DoesNotContain("Età:", page.Text);
    }

    [Fact]
    public async Task AnExistingRegistrationCanBeChanged()
    {
        var page = await (await Open("/iscrizioni/iscrivi/103")).Submit("Salva iscrizione",
            ("Parrocchia", "San Test"), ("Taglia della maglietta", "S"), ("Tutore (facoltativo)", "Ada Prova"),
            ("Ho letto l’informativa sulla privacy", true));
        // The current values are already in the form, and the unchanged guardian is not sent again.
        await (await page.Follow("Modifica iscrizione · Leo Prova")).Submit("Salva iscrizione", ("Taglia della maglietta", "M"));
        var fields = staffApi.Changes[^1].Fields;
        Assert.Equal(("12", "M"), (fields["parishId"], fields["shirtSize"]));
        Assert.DoesNotContain("guardianId", fields.Keys);
    }

    [Fact]
    public async Task ClosedRegistrationsAreShownButCannotBeChanged()
    {
        await browser.Login(staffApi.Ada);
        staffApi.Public["edition"]["participantsOpen"] = false;
        var page = await browser.Open("/iscrizioni");
        Assert.Contains("Iscrizioni chiuse", page.Text);
        Assert.Contains("Ada Prova", page.Text);
        Assert.Null(page.Document.QuerySelector("a[href^='/iscrizioni/iscrivi']"));
        Assert.Contains("Le iscrizioni sono chiuse.", (await browser.Open("/iscrizioni/iscrivi/101")).Text);

        // The form could have been open before the closure.
        await browser.Post("/iscrizioni/iscrivi/101", ("Form.ParishId", "12"), ("Form.ShirtSize", "M"), ("Form.PrivacyRead", "true"));
        Assert.Empty(staffApi.Changes);
    }

    [Theory]
    [InlineData(HttpStatusCode.UnprocessableEntity, "Non è stato possibile leggere gli allegati.")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "Non è stato possibile caricare gli allegati.")]
    public async Task ARefusedDocumentChangesNothing(HttpStatusCode status, string message)
    {
        app.Files.Status = status;
        var page = await (await Open("/iscrizioni/persona/101")).Submit("Salva anagrafica", ("Documento di identità", Photos));
        Assert.StartsWith(message, Assert.Single(page.Errors));
        Assert.Empty(staffApi.Changes);
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden, "Modifica rifiutata.")]
    [InlineData(HttpStatusCode.BadGateway, "Esito della modifica incerto.")]
    public async Task AFailedChangeIsNotReportedAsSaved(HttpStatusCode status, string message)
    {
        var page = await Open("/iscrizioni/persona/101");
        staffApi.Failures["save_person"] = (status, "");
        page = await page.Submit("Salva anagrafica");
        Assert.StartsWith(message, Assert.Single(page.Errors));
        Assert.Empty(page.Notice);
        Assert.Single(staffApi.Changes);
    }
}
