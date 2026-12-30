using Microsoft.Extensions.Caching.StackExchangeRedis;
using StackExchange.Redis;

namespace Amichiamoci.App.Configuration;

/// <summary>Settings bound from the Cache configuration section, for the public answers of the Staff API.</summary>
public sealed class CacheConfiguration
{
    /// <summary>Redis address, for example "redis:6379". Without it, the app caches nothing.</summary>
    public string? Redis { get; set; }

    /// <summary>Lifetime of the edition, its events and its teams, which rarely change.</summary>
    public int InfoSeconds { get; set; } = 6 * 60 * 60;

    /// <summary>Lifetime of matches and standings.</summary>
    public int ResultsSeconds { get; set; } = 30;

    public bool Valid
        => InfoSeconds is >= 1 and <= 86400
        && ResultsSeconds is >= 1 and <= 3600;
}

public static class StaffApiCacheSetup
{
    /// <summary>Registers a cache shared by every instance, only when Redis is configured.</summary>
    public static void AddStaffApiCache(this IServiceCollection services, IConfiguration configuration)
    {
        services
            .AddOptions<CacheConfiguration>()
            .BindConfiguration("Cache")
            .Validate(options => options.Valid, "Set the cache lifetimes to a positive number of seconds, up to a day for InfoSeconds and an hour for ResultsSeconds.")
            .ValidateOnStart();

        var redis = configuration["Cache:Redis"];
        if (string.IsNullOrWhiteSpace(redis))
        {
            return;
        }

        var connection = ConfigurationOptions.Parse(redis);
        // Read from the Staff API without delay while Redis is unreachable, and keep trying to reconnect.
        connection.AbortOnConnectFail = false;
        connection.BacklogPolicy = BacklogPolicy.FailFast;
        connection.ConnectTimeout = 1000;
        connection.AsyncTimeout = 500;
        services.AddStackExchangeRedisCache(options =>
        {
            // Each build uses its own entries, because the cached models may differ from those of another version.
            options.InstanceName = $"amichiamoci:{typeof(Program).Module.ModuleVersionId:N}:";
        });
        services
            .AddOptions<RedisCacheOptions>()
            .Configure<ILogger<CacheConfiguration>>((options, logger) =>
                options.ConnectionMultiplexerFactory = () => Connect(connection, logger));
        // The largest answer that the client accepts from the Staff API.
        services.AddHybridCache(options => options.MaximumPayloadBytes = 4_000_000);
    }

    /// <summary>
    /// Reports an outage once.
    /// The cache library would report every failed operation, so appsettings.json silences it.
    /// </summary>
    private static async Task<IConnectionMultiplexer> Connect(ConfigurationOptions options, ILogger logger)
    {
        var connection = await ConnectionMultiplexer.ConnectAsync(options);
        if (!connection.IsConnected)
        {
            logger.LogWarning("Redis is unreachable. The app reads from the Staff API until it returns.");
        }
        connection.ConnectionFailed += (_, failure) =>
            logger.LogWarning("Redis connection lost with {Reason}. The app reads from the Staff API until it returns.", failure.FailureType);
        return connection;
    }
}
