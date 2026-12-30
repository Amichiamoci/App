using System.Net;
using Amichiamoci.App.Models;

namespace Amichiamoci.App.Services;

public sealed class StorageException(bool invalidFiles = false) : Exception("Storage request failed.")
{
    /// <summary>The service could not read or convert the files, so another attempt needs different ones.</summary>
    public bool InvalidFiles { get; } = invalidFiles;
}

public interface IVirtualFilesystem
{
    /// <summary>Stores the files as one document with the given name and returns its URI.</summary>
    Task<string> Upload(string name, Storage storage, IReadOnlyCollection<IFormFile> files, CancellationToken token);
}

public sealed class VirtualFilesystemClient(HttpClient http) : IVirtualFilesystem
{
    public async Task<string> Upload(
        string name, Storage storage, IReadOnlyCollection<IFormFile> files, CancellationToken token)
    {
        // Only the Staff API can authorize the roots for this registration.
        var roots = storage.Sources.Where(root => root is "app:///" or "drive:///").ToArray();
        if (!roots.Contains(storage.Preferred))
        {
            throw new StorageException();
        }

        using var form = new MultipartFormDataContent();
        form.Add(new StringContent(name), "name");
        form.Add(new StringContent(storage.Preferred), "preferred");
        foreach (var root in roots)
        {
            form.Add(new StringContent(root), "schemes[]");
        }
        foreach (var file in files)
        {
            form.Add(new StreamContent(file.OpenReadStream()), "files[]", "upload");
        }

        try
        {
            using var result = await http.PostAsync("store", form, token);
            if (result.StatusCode != HttpStatusCode.Created)
            {
                throw new StorageException(invalidFiles: result.StatusCode == HttpStatusCode.UnprocessableEntity);
            }

            // A fallback may change the scheme, but the owner-bound name must match exactly.
            var stored = await result.Content.ReadAsStringAsync(token);
            if (!roots.Any(root => stored == root + name))
            {
                throw new StorageException();
            }
            return stored;
        }
        catch (Exception error) when (error is HttpRequestException ||
            error is OperationCanceledException && !token.IsCancellationRequested)
        {
            throw new StorageException();
        }
    }
}
