using Amichiamoci.App.Configuration;
using Amichiamoci.App.Services;
using Microsoft.AspNetCore.Http;

namespace Amichiamoci.Tests.Services;

public class UploadedDocumentTests
{
    private const int Megabyte = 1024 * 1024;

    private static IFormFile File(string name, long size = 1) => new FormFile(Stream.Null, 0, size, "files", name);

    [Theory]
    [InlineData(".pdf", "documento.PDF")]
    [InlineData(".pdf", "foto.jpeg")]
    [InlineData(".pdf", "fronte.jpg", "retro.png", "allegato.webp", "altro.pdf")]
    [InlineData(".doc", "certificato.doc")]
    [InlineData(".docx", "certificato.DOCX")]
    public void AttachmentsBecomeOnePdfOrWordDocument(string extension, params string[] names)
    {
        IFormFile[] files = [.. names.Select(name => File(name))];
        Assert.Null(UploadedDocument.Validate(files, new()));
        Assert.Equal(extension, UploadedDocument.ResultExtension(files));
    }

    [Theory]
    [InlineData("va allegato da solo", "due.docx", "uno.pdf")]
    [InlineData("va allegato da solo", "due.docx", "uno.doc")]
    [InlineData("solo file PDF", "foglio.xlsx")]
    [InlineData("solo file PDF", "pagina.pdf.html")]
    [InlineData("solo file PDF", "senza-estensione")]
    public void UnsupportedAttachmentsAreExplained(string error, params string[] names) =>
        Assert.Contains(error, UploadedDocument.Validate([.. names.Select(name => File(name))], new()));

    [Fact]
    public void AttachmentsAreLimitedInNumber()
    {
        IFormFile[] files = [.. Enumerable.Range(0, UploadedDocument.MaxFiles).Select(index => File($"{index}.jpg"))];
        Assert.Null(UploadedDocument.Validate(files, new()));
        Assert.Contains("al massimo 10 file", UploadedDocument.Validate([.. files, files[0]], new()));
    }

    // With requests of at most 5 MB, one is reserved for the other fields.
    [Theory]
    [InlineData(null, 2 * Megabyte, 2 * Megabyte)]
    [InlineData("2 MB ciascuno", 2 * Megabyte + 1)]
    [InlineData("totale di al massimo 4 MB", 2 * Megabyte, 2 * Megabyte, 1)]
    [InlineData("non vuoti", 0)]
    public void AttachmentsAreLimitedInSize(string? error, params int[] sizes)
    {
        var limits = new UploadConfiguration { MaxFileMegabytes = 2, MaxRequestMegabytes = 5 };
        var result = UploadedDocument.Validate([.. sizes.Select(size => File("a.pdf", size))], limits);
        if (error is null)
        {
            Assert.Null(result);
        }
        else
        {
            Assert.Contains(error, result);
        }
    }
}
