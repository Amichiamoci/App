using System.Net;
using Amichiamoci.App.Models;
using Amichiamoci.App.Services;
using Microsoft.AspNetCore.Http;

namespace Amichiamoci.Tests.Services;

public class VirtualFilesystemClientTests
{
    private const string Name = "documenti/test.pdf";

    private readonly FakeVirtualFilesystem files = new();

    private Task<string> Upload(params string[] roots) =>
        new VirtualFilesystemClient(new(files) { BaseAddress = new("http://files.invalid/") }).Upload(
            Name, new("drive:///", roots), [File("fronte Ada.jpg", "1"), File("retro.pdf", "2")], default);

    private static IFormFile File(string name, string contents) =>
        new FormFile(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(contents)), 0, contents.Length, "files", name);

    [Fact]
    public async Task SendsTheFilesInOrderWithoutTheirNames()
    {
        Assert.Equal("drive:///" + Name, await Upload("app:///", "drive:///", "ftp:///"));
        var upload = Assert.Single(files.Uploads);
        Assert.Equal((Name, "drive:///"), (upload.Name, upload.Preferred));
        // The app forwards only the two archives that it knows.
        Assert.Equal(["app:///", "drive:///"], upload.Schemes);
        Assert.Equal([("upload", "1"), ("upload", "2")], upload.Files);
    }

    [Theory]
    [InlineData("app:///" + Name, true)]
    [InlineData("drive:///documenti/altro.pdf", false)]
    [InlineData("ftp:///" + Name, false)]
    [InlineData("", false)]
    public async Task AcceptsOnlyTheRequestedNameInAPermittedArchive(string address, bool accepted)
    {
        files.Address = _ => address;
        if (accepted)
        {
            Assert.Equal(address, await Upload("drive:///", "app:///"));
        }
        else
        {
            await Assert.ThrowsAsync<StorageException>(() => Upload("drive:///", "app:///"));
        }
    }

    [Fact]
    public async Task RefusesAnArchiveThatWasNotPermitted()
    {
        files.Address = _ => "app:///" + Name;
        await Assert.ThrowsAsync<StorageException>(() => Upload("drive:///"));
        files.Uploads.Clear();
        await Assert.ThrowsAsync<StorageException>(() => Upload("app:///"));
        Assert.Empty(files.Uploads);
    }

    [Theory]
    [InlineData(HttpStatusCode.UnprocessableEntity, true)]
    [InlineData(HttpStatusCode.BadRequest, false)]
    [InlineData(HttpStatusCode.ServiceUnavailable, false)]
    public async Task DistinguishesUnreadableFilesFromOutages(HttpStatusCode status, bool invalidFiles)
    {
        files.Status = status;
        var error = await Assert.ThrowsAsync<StorageException>(() => Upload("drive:///"));
        Assert.Equal(invalidFiles, error.InvalidFiles);
    }

    [Fact]
    public async Task UnreachableServiceIsAFailure()
    {
        var client = new VirtualFilesystemClient(new StubHandler(HttpResponseMessage (_) => throw new HttpRequestException()).Client());
        await Assert.ThrowsAsync<StorageException>(() => client.Upload(Name, new("app:///", ["app:///"]), [File("a.pdf", "1")], default));
    }
}
