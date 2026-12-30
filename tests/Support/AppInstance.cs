using System.Collections;
using System.Net;
using Amichiamoci.App.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Amichiamoci.Tests.Support;

/// <summary>
/// One running copy of the app, configured as in production.
/// Several copies in a test share only what the test gives them, like containers on different servers.
/// Settings can be added or replaced with a collection initializer.
/// </summary>
public sealed class AppInstance(FakeStaffApi staffApi) : WebApplicationFactory<Program>, IEnumerable
{
    private readonly Dictionary<string, string> settings = new()
    {
        ["Application:ApiBaseUrl"] = FakeStaffApi.Url,
        ["Application:ApiToken"] = FakeStaffApi.Token,
        ["Application:PublicBaseUrl"] = Browser.Site,
        ["DataProtection:Secrets:0"] = "test-secret-shared-by-the-instances-0001",
        ["RequestLog:Directory"] = Path.Combine(Path.GetTempPath(), "amichiamoci-tests", Guid.NewGuid().ToString("N"))
    };

    public FakeVirtualFilesystem Files { get; } = new();

    public LogCollector Log { get; } = new();

    /// <summary>Enables external login through a simulated Google, GitHub and Facebook.</summary>
    public FakeProvider? Provider { get; init; }

    /// <summary>Turns the cache on. Instances with the same one share it like the containers around one Redis.</summary>
    public FakeRedis? Redis { get; init; }

    /// <summary>Address of the computer that connects to the app: the visitor, or a proxy.</summary>
    public string ClientAddress { get; init; } = "203.0.113.7";

    /// <summary>Moves the clock that decides when a sign-in cookie expires.</summary>
    public TimeSpan ClockOffset { get; init; }

    public string LogFolder => settings["RequestLog:Directory"];

    public void Add(string setting, string value) => settings[setting] = value;

    public IEnumerator GetEnumerator() => settings.GetEnumerator();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Production");
        builder.ConfigureLogging(logging => logging.AddProvider(Log));
        builder.ConfigureServices(services =>
        {
            services.AddSingleton<IStartupFilter>(new Connection(IPAddress.Parse(ClientAddress)));
            services.AddSingleton<TimeProvider>(new ShiftedClock(ClockOffset));
            services.AddHttpClient<IApiClient, ApiClient>().ConfigurePrimaryHttpMessageHandler(() => staffApi);
            services.AddHttpClient<IVirtualFilesystem, VirtualFilesystemClient>().ConfigurePrimaryHttpMessageHandler(() => Files);
        });
        if (Redis is not null)
        {
            Add("Cache:Redis", "redis.invalid:6379");
            builder.ConfigureServices(services => services.AddSingleton<IDistributedCache>(Redis));
        }
        if (Provider is not null)
        {
            builder.ConfigureServices(Provider.Configure);
            foreach (var name in new[] { "Google", "GitHub", "Facebook" })
            {
                Add($"Social:{name}:ClientId", FakeProvider.ClientId);
                Add($"Social:{name}:ClientSecret", "client-secret");
            }
        }
        foreach (var (setting, value) in settings)
        {
            builder.UseSetting(setting, value);
        }
    }

    private sealed class ShiftedClock(TimeSpan offset) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + offset;
    }

    /// <summary>The test server has no network, so give each request the address of its sender.</summary>
    private sealed class Connection(IPAddress address) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, following) =>
            {
                context.Connection.RemoteIpAddress = address;
                return following();
            });
            next(app);
        };
    }
}
