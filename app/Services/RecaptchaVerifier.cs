using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Amichiamoci.App.Configuration;
using Microsoft.Extensions.Options;

namespace Amichiamoci.App.Services;

/// <summary>
/// Checks the reCAPTCHA v3 token sent with a password login and refuses it whenever Google cannot confirm it.
/// Accepts every login when no credentials are configured.
/// </summary>
public sealed class RecaptchaVerifier(
    HttpClient http,
    IOptions<RecaptchaConfiguration> options,
    IOptions<AppConfiguration> application
)
{
    public async Task<bool> Verify(string? response, CancellationToken token)
    {
        var settings = options.Value;
        if (!settings.Enabled)
        {
            return true;
        }
        if (string.IsNullOrWhiteSpace(response) || response.Length > 8192)
        {
            return false;
        }

        try
        {
            // Google accepts each token once, which also prevents replays across instances.
            using var payload = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["secret"] = settings.SecretKey!,
                ["response"] = response
            });
            using var result = await http.PostAsync("siteverify", payload, token);
            return result.StatusCode == HttpStatusCode.OK
                && await result.Content.ReadFromJsonAsync<Verification>(token) is { } verification
                && Accepts(verification, settings);
        }
        catch (Exception error) when (!token.IsCancellationRequested
            && error is HttpRequestException or JsonException or NotSupportedException or OperationCanceledException)
        {
            return false;
        }
    }

    private bool Accepts(Verification verification, RecaptchaConfiguration settings)
    {
        var now = DateTimeOffset.UtcNow;
        var hostname = settings.Hostname ?? new Uri(application.Value.PublicBaseUrl).Host;
        return verification is { Success: true, Action: "login", ChallengeTime: { } issued }
            && verification.Errors is not { Length: > 0 }
            && verification.Score >= settings.MinimumScore
            && string.Equals(verification.Hostname, hostname, StringComparison.OrdinalIgnoreCase)
            && issued >= now.AddMinutes(-2)
            && issued <= now.AddSeconds(10);
    }

    private sealed record Verification(
        bool Success,
        double Score,
        string? Action,
        string? Hostname,
        [property: JsonPropertyName("challenge_ts")] DateTimeOffset? ChallengeTime,
        [property: JsonPropertyName("error-codes")] string[]? Errors
    );
}
