using System.Net;

namespace Amichiamoci.Tests.Support;

/// <summary>Stores nothing and records what the app asked VirtualFS to store.</summary>
public sealed class FakeVirtualFilesystem : HttpMessageHandler
{
    public sealed record Upload(string Name, string Preferred, string[] Schemes, (string FileName, string Contents)[] Files);

    public List<Upload> Uploads { get; } = [];

    /// <summary>Anything but Created makes the upload fail.</summary>
    public HttpStatusCode Status { get; set; } = HttpStatusCode.Created;

    /// <summary>Address of the stored document, which normally follows the request.</summary>
    public Func<Upload, string> Address { get; set; } = upload => upload.Preferred + upload.Name;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        Assert.Equal(("POST", "/store"), (request.Method.Method, request.RequestUri!.AbsolutePath));
        var parts = new List<(string Field, string? FileName, string Contents)>();
        foreach (var part in Assert.IsType<MultipartFormDataContent>(request.Content))
        {
            var disposition = part.Headers.ContentDisposition!;
            parts.Add((disposition.Name!.Trim('"'), disposition.FileName, await part.ReadAsStringAsync(token)));
        }
        string[] Values(string field) => [.. parts.Where(part => part.Field == field).Select(part => part.Contents)];
        var upload = new Upload(
            Values("name").Single(),
            Values("preferred").Single(),
            Values("schemes[]"),
            [.. parts.Where(part => part.Field == "files[]").Select(part => (part.FileName!, part.Contents))]);
        Uploads.Add(upload);
        return new(Status) { Content = new StringContent(Status == HttpStatusCode.Created ? Address(upload) : "upstream detail") };
    }
}
