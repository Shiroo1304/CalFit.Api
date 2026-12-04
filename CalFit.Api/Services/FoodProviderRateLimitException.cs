using System.Net;
using System.Text.Json;

namespace CalFit.Api.Services;

public sealed class FoodProviderRateLimitException(string category, int? retrySeconds, bool requestTooLarge = false)
    : HttpRequestException("Groq rate limit reached.", null, HttpStatusCode.TooManyRequests)
{
    public string Category { get; } = category;
    public int? RetrySeconds { get; } = retrySeconds;
    public bool RequestTooLarge { get; } = requestTooLarge;
    public string UserMessage => RequestTooLarge ? $"Groq rejected this image analysis request because it exceeds its {Category}. Reduce the request size/output-token budget or use a model/plan with a higher limit." : $"Groq food analysis reached its {Category}. " +
        (RetrySeconds is int seconds ? $"Try again in {seconds} seconds." : "Wait for the provider limit to reset; check Groq Usage and Limits for timing.");

    public static FoodProviderRateLimitException From(HttpResponseMessage response, string body)
    {
        // Inspect provider detail locally but never expose/log its raw message (organization IDs etc.).
        string message = "";
        try
        {
            using var json = JsonDocument.Parse(body);
            if (json.RootElement.TryGetProperty("error", out var error) && error.ValueKind == JsonValueKind.Object
                && error.TryGetProperty("message", out var value) && value.ValueKind == JsonValueKind.String)
                message = value.GetString()?.ToLowerInvariant() ?? "";
        }
        catch (JsonException) { }
        string category = message.Contains("output tokens per minute") || message.Contains("otpm") ? "output-token-per-minute limit"
            : message.Contains("tokens per minute") || message.Contains("tpm") ? "token-per-minute limit"
            : message.Contains("tokens per day") || message.Contains("tpd") ? "daily token limit"
            : message.Contains("requests per minute") || message.Contains("rpm") ? "request-per-minute limit"
            : message.Contains("requests per day") || message.Contains("rpd") ? "daily request limit"
            : "provider rate or quota limit";
        var retry = response.Headers.RetryAfter;
        double? delay = retry?.Delta?.TotalSeconds ?? (retry?.Date is DateTimeOffset date ? (date - DateTimeOffset.UtcNow).TotalSeconds : null);
        int? seconds = delay is double d && double.IsFinite(d) && d <= int.MaxValue ? (int)Math.Clamp(Math.Ceiling(d), 1, int.MaxValue) : null;
        return new(category, seconds, message.Contains("request too large"));
    }
}
