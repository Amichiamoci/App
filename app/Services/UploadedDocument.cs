using Amichiamoci.App.Configuration;

namespace Amichiamoci.App.Services;

/// <summary>Rules for the files attached to a form, which VirtualFS turns into one PDF or Word document.</summary>
public static class UploadedDocument
{
    public const int MaxFiles = 10;

    private static readonly string[] Word = [".doc", ".docx"];
    private static readonly string[] Mergeable = [".pdf", ".jpg", ".jpeg", ".png", ".webp"];

    /// <summary>
    /// Value of the accept attribute for file inputs.
    /// Media types are needed to drag files, and make iPhones convert their photos to JPEG.
    /// </summary>
    public static string Accept { get; } = string.Join(',',
    [
        .. Mergeable,
        .. Word,
        "application/pdf",
        "image/jpeg",
        "image/png",
        "image/webp",
        "application/msword",
        "application/vnd.openxmlformats-officedocument.wordprocessingml.document"
    ]);

    /// <summary>Returns an Italian error message, or null when the files can be sent to VirtualFS.</summary>
    public static string? Validate(IReadOnlyCollection<IFormFile> files, UploadConfiguration limits)
    {
        if (files.Count > MaxFiles)
        {
            return $"Allega al massimo {MaxFiles} file.";
        }
        if (files.Any(file => file.Length == 0))
        {
            return "Allega solo file non vuoti.";
        }
        if (files.Any(file => file.Length > limits.MaxFileBytes))
        {
            return $"Allega file di al massimo {limits.MaxFileMegabytes} MB ciascuno.";
        }
        if (files.Sum(file => file.Length) > limits.MaxTotalBytes)
        {
            return $"Allega file per un totale di al massimo {limits.MaxTotalMegabytes} MB.";
        }
        if (files.Any(file => !Mergeable.Contains(Extension(file)) && !Word.Contains(Extension(file))))
        {
            return "Allega solo file PDF, immagini JPG, PNG o WebP, oppure un documento Word.";
        }
        if (files.Count > 1 && files.Any(file => Word.Contains(Extension(file))))
        {
            return "Un documento Word va allegato da solo, senza altri file.";
        }
        return null;
    }

    /// <summary>Extension of the resulting document: a Word file keeps its own and everything else becomes a PDF.</summary>
    public static string ResultExtension(IReadOnlyCollection<IFormFile> files) =>
        files.Count == 1 && Word.Contains(Extension(files.Single())) ? Extension(files.Single()) : ".pdf";

    private static string Extension(IFormFile file) => Path.GetExtension(file.FileName).ToLowerInvariant();
}
