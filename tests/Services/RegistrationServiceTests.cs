using System.Net;
using Amichiamoci.App.Models;
using Amichiamoci.App.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Amichiamoci.Tests.Services;

/// <summary>Checks that a document is stored first and that the Staff API then receives its address.</summary>
public sealed class RegistrationServiceTests : IDisposable
{
    private static readonly PersonUpdate Ada = new(
        101, "Ada", "Prova", new(2000, 2, 29), "Roma", "TSTTST00B29H501K", 1, new(2030, 4, 5), null);

    private readonly FakeStaffApi staffApi = new();
    private readonly AppInstance app;
    private readonly RegistrationService registration;

    public RegistrationServiceTests()
    {
        app = new(staffApi);
        registration = app.Services.CreateScope().ServiceProvider.GetRequiredService<RegistrationService>();
        staffApi.Ada.Session = "session";
    }

    public void Dispose() => app.Dispose();

    private static IFormFile File(string name) => new FormFile(new MemoryStream("test"u8.ToArray()), 0, 4, "files", name);

    private Task SavePerson(params IFormFile[] files) =>
        registration.SavePerson("session", new("drive:///", ["app:///", "drive:///"]), Ada, files, default);

    [Fact]
    public async Task WithoutAttachmentsNothingIsStored()
    {
        await SavePerson();
        Assert.Empty(app.Files.Uploads);
        Assert.DoesNotContain("documentUri", Assert.Single(staffApi.Changes).Fields.Keys);
    }

    [Theory]
    [InlineData(@"^documenti/[0-9a-f]{32}\.pdf$", "fronte.jpg", "retro.jpg")]
    [InlineData(@"^documenti/[0-9a-f]{32}\.docx$", "carta.DOCX")]
    public async Task DocumentsReceiveAnUnpredictableName(string pattern, params string[] names)
    {
        await SavePerson([.. names.Select(File)]);
        await SavePerson([.. names.Select(File)]);
        Assert.All(app.Files.Uploads, upload => Assert.Matches(pattern, upload.Name));
        Assert.Equal(2, app.Files.Uploads.Select(upload => upload.Name).Distinct().Count());
        Assert.Equal(
            app.Files.Uploads.Select(upload => "drive:///" + upload.Name),
            staffApi.Changes.Select(change => change.Fields["documentUri"]));
    }

    [Fact]
    public async Task CertificatesHaveTheirOwnFolder()
    {
        await registration.SaveParticipant(
            "session", new("app:///", ["app:///"]), new(101, 2026, 12, "M", null), [File("certificato.pdf")], default);
        var address = Assert.Single(staffApi.Changes).Fields["certificateUri"];
        Assert.Matches(@"^app:///certificati/[0-9a-f]{32}\.pdf$", address);
    }

    [Fact]
    public async Task FailedUploadChangesNothing()
    {
        app.Files.Status = HttpStatusCode.ServiceUnavailable;
        await Assert.ThrowsAsync<StorageException>(() => SavePerson(File("a.pdf")));
        Assert.Empty(staffApi.Changes);
    }

    /// <summary>The organizers have to look for a document that the Staff API may not know.</summary>
    [Fact]
    public async Task DocumentWithoutAConfirmedChangeIsReported()
    {
        staffApi.Failures["save_person"] = (HttpStatusCode.BadGateway, "");
        await Assert.ThrowsAsync<ApiException>(() => SavePerson(File("a.pdf")));
        Assert.Single(staffApi.Changes);
        Assert.Contains("needs storage reconciliation", app.Log.Text);
    }
}
