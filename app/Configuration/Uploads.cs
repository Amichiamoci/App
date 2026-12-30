using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.Options;

namespace Amichiamoci.App.Configuration;

/// <summary>
/// Size limits bound from the Uploads configuration section.
/// VirtualFS reads the same environment variables and has the same defaults in fs-microservice/config/uploads.ini.
/// </summary>
public sealed class UploadConfiguration
{
    private const long Megabyte = 1024 * 1024;

    /// <summary>Largest size of each attached file.</summary>
    public int MaxFileMegabytes { get; set; } = 16;

    /// <summary>Largest size of a whole request, which carries every file of a form with its other fields.</summary>
    public int MaxRequestMegabytes { get; set; } = 48;

    /// <summary>Largest total size of the files of one form, which leaves one megabyte for the rest of the request.</summary>
    public int MaxTotalMegabytes => MaxRequestMegabytes - 1;

    public long MaxFileBytes => MaxFileMegabytes * Megabyte;

    public long MaxTotalBytes => MaxTotalMegabytes * Megabyte;

    public long MaxRequestBytes => MaxRequestMegabytes * Megabyte;

    public bool Valid => MaxFileMegabytes > 0 && MaxRequestMegabytes > MaxFileMegabytes;
}

public static class UploadSetup
{
    /// <summary>Applies the configured limits to the web server and to the forms it reads.</summary>
    public static void AddUploadLimits(this IServiceCollection services)
    {
        services
            .AddOptions<UploadConfiguration>()
            .BindConfiguration("Uploads")
            .Validate(options => options.Valid, "Set a positive upload limit for each file and a larger one for the whole request.")
            .ValidateOnStart();
        services
            .AddOptions<KestrelServerOptions>()
            .Configure<IOptions<UploadConfiguration>>((kestrel, uploads) =>
                kestrel.Limits.MaxRequestBodySize = uploads.Value.MaxRequestBytes);
        // Form validation checks each file, because it can explain the problem to the user.
        services
            .AddOptions<FormOptions>()
            .Configure<IOptions<UploadConfiguration>>((form, uploads) =>
                form.MultipartBodyLengthLimit = uploads.Value.MaxRequestBytes);
    }
}
