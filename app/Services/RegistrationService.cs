using Amichiamoci.App.Models;

namespace Amichiamoci.App.Services;

/// <summary>Saves profiles and registrations, storing the attached document before sending its reference to the Staff API.</summary>
public sealed class RegistrationService(
    IApiClient api,
    IVirtualFilesystem files,
    ILogger<RegistrationService> logger
)
{
    public async Task<RegistrationState> Read(string session, CancellationToken token)
    {
        var edition = api.Edition(token, fresh: true);
        var people = api.MyPeople(session, token);
        await Task.WhenAll(edition, people);
        return new(await edition, await people);
    }

    public async Task SavePerson(string session, Storage storage, PersonUpdate person, IReadOnlyCollection<IFormFile> attachments, CancellationToken token)
    {
        if (attachments.Count == 0)
        {
            await api.SavePerson(session, person, token);
            return;
        }

        var uri = await files.Upload(UniqueName("documenti", attachments), storage, attachments, token);
        await Submit(() => api.SavePerson(session, person with { DocumentUri = uri }, token));
    }

    public async Task SaveParticipant(string session, Storage storage, ParticipantUpdate participant, IReadOnlyCollection<IFormFile> attachments, CancellationToken token)
    {
        if (attachments.Count == 0)
        {
            await api.SaveParticipant(session, participant, token);
            return;
        }

        var uri = await files.Upload(UniqueName("certificati", attachments), storage, attachments, token);
        await Submit(() => api.SaveParticipant(session, participant with { CertificateUri = uri }, token));
    }

    private static string UniqueName(string directory, IReadOnlyCollection<IFormFile> attachments) =>
        $"{directory}/{Guid.NewGuid():N}{UploadedDocument.ResultExtension(attachments)}";

    private async Task Submit(Func<Task> save)
    {
        try
        {
            await save();
        }
        catch (Exception error) when (error is ApiException or OperationCanceledException)
        {
            // The Staff API exposes presence flags only, so an upload left after a failed submission needs manual review.
            logger.LogWarning("A document submission needs storage reconciliation.");
            throw;
        }
    }
}
