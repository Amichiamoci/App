using System.Net;
using Microsoft.AspNetCore.HttpLogging;
using Microsoft.Extensions.Options;

namespace Amichiamoci.App.Configuration;

/// <summary>Settings bound from the RequestLog configuration section.</summary>
public sealed class RequestLogConfiguration
{
    public const string FilePrefix = "requests-";

    /// <summary>Folder of the files, relative to the app. The Dockerfile declares a volume for the default one.</summary>
    public string Directory { get; set; } = "logs";

    /// <summary>Size at which a new file starts.</summary>
    public int MaxFileMegabytes { get; set; } = 10;

    /// <summary>Files to keep. A new file also starts every day, so this is the largest number of days too.</summary>
    public int MaxFiles { get; set; } = 30;

    public bool Valid
        => !string.IsNullOrWhiteSpace(Directory)
        && MaxFileMegabytes is >= 1 and <= 1024
        && MaxFiles is >= 1 and <= 1000;
}

/// <summary>Records who requested what in rotating files, for security investigations.</summary>
public static class RequestLogSetup
{
    public static void AddRequestLog(this IServiceCollection services)
    {
        services
            .AddOptions<RequestLogConfiguration>()
            .BindConfiguration("RequestLog")
            .Validate(options => options.Valid, "Set the request log folder, a file size from 1 to 1024 MiB and from 1 to 1000 files.")
            .ValidateOnStart();
        services.AddW3CLogging(_ => { });
        services
            .AddOptions<W3CLoggerOptions>()
            .Configure<IOptions<RequestLogConfiguration>, IHostEnvironment>((log, settings, environment) =>
            {
                log.LogDirectory = Path.Combine(environment.ContentRootPath, settings.Value.Directory);
                // Instances on the same server can share the folder, but never a file.
                log.FileName = $"{RequestLogConfiguration.FilePrefix}{Environment.MachineName}-";
                log.FileSizeLimit = settings.Value.MaxFileMegabytes * 1024 * 1024;
                log.RetainedFileCountLimit = settings.Value.MaxFiles;
                // Query strings, cookies and referrers can hold login codes and personal data, so leave them out.
                log.LoggingFields = W3CLoggingFields.Date
                    | W3CLoggingFields.Time
                    | W3CLoggingFields.ClientIpAddress
                    | W3CLoggingFields.Method
                    | W3CLoggingFields.UriStem
                    | W3CLoggingFields.ProtocolStatus
                    | W3CLoggingFields.TimeTaken
                    | W3CLoggingFields.UserAgent;
            });
    }

    /// <summary>Logs every request except the health checks that the container sends to itself.</summary>
    public static void UseRequestLog(this WebApplication app)
    {
        PrepareFolder(app);
        app.UseWhen(
            context => !(context.Request.Path.StartsWithSegments("/health")
                && context.Connection.RemoteIpAddress is { } client
                && IPAddress.IsLoopback(client)),
            logged => logged.UseW3CLogging());
    }

    /// <summary>
    /// Checks that the folder is writable, because the logger does not report it, and removes the oldest files.
    /// Each instance rotates only its own files, so those of replaced containers would otherwise remain forever.
    /// </summary>
    private static void PrepareFolder(WebApplication app)
    {
        var settings = app.Services.GetRequiredService<IOptions<RequestLogConfiguration>>().Value;
        var folder = new DirectoryInfo(app.Services.GetRequiredService<IOptions<W3CLoggerOptions>>().Value.LogDirectory);
        try
        {
            folder.Create();
            var probe = Path.Combine(folder.FullName, Path.GetRandomFileName());
            using (new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None, bufferSize: 1, FileOptions.DeleteOnClose))
            {
            }

            var expired = folder
                .GetFiles(RequestLogConfiguration.FilePrefix + "*")
                .OrderByDescending(file => file.LastWriteTimeUtc)
                .Skip(settings.MaxFiles);
            foreach (var file in expired)
            {
                file.Delete();
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            app.Logger.LogError(error, "Requests are not being logged because the folder {Folder} is not writable.", folder.FullName);
        }
    }
}
