
using CalFit.Api.Models;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace CalFit.Api.Services;

public class FoodAiService
{
    private readonly HttpClient _http;
    private readonly IConfiguration _configuration;
    private readonly NutritionEstimateProtector _estimates;
    private readonly ILogger<FoodAiService>? _logger;

    public FoodAiService(
        HttpClient http,
        IConfiguration configuration, NutritionEstimateProtector estimates, ILogger<FoodAiService>? logger = null)
    {
        _http = http; _estimates = estimates; _logger = logger;
        _configuration = configuration;
    }

    public async Task<FoodAnalysisResult> AnalyzeAsync(
        byte[] imageBytes,
        string mimeType,
        double? weightGrams = null, CancellationToken cancellationToken = default, string owner = "")
    {
        string apiKey = _configuration["Groq:ApiKey"]
            ?? throw new InvalidOperationException(
                "Groq API key is not configured.");

        string model = _configuration["Groq:Model"]
            ?? throw new InvalidOperationException("Configure a vision-capable Groq model.");

        string imageUrl =
            $"data:{mimeType};base64,{Convert.ToBase64String(imageBytes)}";

        if (weightGrams is not > 0 || !double.IsFinite(weightGrams.Value) || weightGrams > 10000)
            throw new ArgumentException("A positive measured food weight is required.");
        if (string.IsNullOrWhiteSpace(owner)) throw new ArgumentException("An authenticated user is required.");
        string prompt = "Identify food in this image, including Filipino dishes. The measured edible portion weighs " +
            weightGrams.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) + " grams. Do not estimate or change its weight. " +
            "Estimate calories, protein, carbs and fat FOR THIS MEASURED PORTION. Return ONLY JSON with: " +
            "isFood (boolean), foodName (string), calories (number or null), proteinGrams (number or null), carbsGrams (number or null), fatGrams (number or null), confidence (string), notes (string). " +
            "Use null for unavailable values, not zero. No markdown. If not food, isFood=false. Keep notes short.";

        var requestBody = new
        {
            model,
            messages = new object[]
            {
                new
                {
                    role = "user",
                    content = new object[]
                    {
                        new
                        {
                            type = "text",
                            text = prompt
                        },
                        new
                        {
                            type = "image_url",
                            image_url = new
                            {
                                url = imageUrl
                            }
                        }
                    }
                }
            },
            temperature = 0.2,
            max_tokens = 600
        };

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            "https://api.groq.com/openai/v1/chat/completions");

        request.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", apiKey);

        request.Content = JsonContent.Create(requestBody);

        using var response = await _http.SendAsync(request, cancellationToken);

        string responseJson =
            await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {

            if (response.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
            {
                var limit = FoodProviderRateLimitException.From(response, responseJson);
                _logger?.LogWarning("Groq HTTP 429 for {Model}: {Category}; Retry-After seconds: {RetrySeconds}; request too large: {RequestTooLarge}.", model, limit.Category, limit.RetrySeconds, limit.RequestTooLarge);
                throw limit;
            }
            _logger?.LogWarning("Groq food analysis returned HTTP {Status} for {Model}.", (int)response.StatusCode, model);
            throw new HttpRequestException(
                $"Groq returned HTTP {(int)response.StatusCode}.", null, response.StatusCode);
        }

        var result = ParseIdentification(responseJson, _logger);
        if (result == null) throw new InvalidDataException("Unable to read food identification.");
        if (!result.IsFood) return new FoodAnalysisResult { IsFood = false };
        double? Per100(double? amount)
        {
            if (amount.HasValue && (!double.IsFinite(amount.Value) || amount < 0 || amount > 1000000))
                throw new InvalidDataException("Groq returned an invalid nutrient estimate.");
            return amount * 100d / weightGrams.Value;
        }
        var nutrition = new NutritionSnapshot
        {
            EstimateId = Guid.NewGuid().ToString("N"), Source = "Groq Vision", Description = result.FoodName, DataType = "AI estimate",
            MatchWarning = "AI-estimated nutrition for a measured portion. Values may differ from the actual recipe and preparation.",
            Nutrients = new() { new(1008,"Energy","kcal",Per100(result.Calories)), new(1003,"Protein","g",Per100(result.ProteinGrams)),
                new(1005,"Carbohydrate","g",Per100(result.CarbsGrams)), new(1004,"Total fat","g",Per100(result.FatGrams)) }
        }.Scale(weightGrams.Value);
        nutrition = nutrition with { AnalysisToken = _estimates.Issue(nutrition, owner) };
        _logger?.LogInformation("Groq portion estimate parsed; returning nutrition without a USDA lookup.");
        return new FoodAnalysisResult
        {
            IsFood = true, FoodName = result.FoodName, WeightGrams = weightGrams.Value, Confidence = result.Confidence,
            Notes = result.Notes, Nutrition = nutrition, Matches = new(),
            Calories = (int)Math.Round(nutrition.Value(1008, "kcal") ?? 0),
            ProteinGrams = nutrition.Value(1003, "g") ?? 0, CarbsGrams = nutrition.Value(1005, "g") ?? 0, FatGrams = nutrition.Value(1004, "g") ?? 0
        };
    }
    public static FoodIdentification ParseIdentification(string responseJson, ILogger<FoodAiService>? logger = null)
    {
        try
        {
            using var envelope = JsonDocument.Parse(responseJson);
            if (!envelope.RootElement.TryGetProperty("choices", out var choices) || choices.ValueKind != JsonValueKind.Array || choices.GetArrayLength() == 0)
                throw new InvalidDataException("Groq returned no food identification choices.");
            var choice = choices[0];
            string? finish = choice.TryGetProperty("finish_reason", out var reason) && reason.ValueKind == JsonValueKind.String ? reason.GetString() : null;
            string? output = choice.TryGetProperty("message", out var message) && message.ValueKind == JsonValueKind.Object
                && message.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.String ? content.GetString() : null;
            logger?.LogInformation("Groq response: finish reason {Finish}; visible content length {Length}.", finish, output?.Length ?? 0);
            if (finish == "length") throw new InvalidDataException("Groq output was truncated. Review the model reasoning/output-token settings and quota.");
            if (string.IsNullOrWhiteSpace(output)) throw new InvalidDataException("Groq returned no visible food identification JSON. Check the model output/reasoning settings.");
            output = output.Trim();
            if (output.StartsWith("```", StringComparison.Ordinal) && output.EndsWith("```", StringComparison.Ordinal))
            {
                int newline = output.IndexOf('\n');
                if (newline >= 0) output = output[(newline + 1)..^3].Trim();
            }
            using var body = JsonDocument.Parse(output);
            if (body.RootElement.ValueKind != JsonValueKind.Object)
                throw new InvalidDataException("Groq did not return a food identification object.");
            var properties = body.RootElement.EnumerateObject().ToList();
            var foodFlag = properties.FirstOrDefault(p => p.Name.Equals("isFood", StringComparison.OrdinalIgnoreCase));
            if (foodFlag.Value.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                throw new InvalidDataException("Groq response is missing a valid isFood boolean.");
            var identification = JsonSerializer.Deserialize<FoodIdentification>(output, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                ?? throw new InvalidDataException("Unable to read food identification.");
            if (identification.IsFood && string.IsNullOrWhiteSpace(identification.FoodName))
                throw new InvalidDataException("Groq identified food but did not provide its name.");
            return identification;
        }
        catch (JsonException ex)
        {
            logger?.LogWarning("Groq returned invalid identification JSON at line {Line}, byte {Byte}.", ex.LineNumber, ex.BytePositionInLine);
            throw new InvalidDataException("Groq returned invalid food identification JSON. Try again or check the model's JSON support.");
        }
    }

}
public sealed class FoodIdentification
{
    public bool IsFood { get; set; }
    public string FoodName { get; set; } = "";
    public string SearchQuery { get; set; } = "";
    public double? Calories { get; set; }
    public double? ProteinGrams { get; set; }
    public double? CarbsGrams { get; set; }
    public double? FatGrams { get; set; }
    public string Confidence { get; set; } = "";
    public string Notes { get; set; } = "";
}
public sealed class FoodAnalysisResult
{
    public bool IsFood { get; set; }
    public string FoodName { get; set; } = "";
    public double WeightGrams { get; set; }
    public int Calories { get; set; }
    public double ProteinGrams { get; set; }
    public double CarbsGrams { get; set; }
    public double FatGrams { get; set; }
    public string Confidence { get; set; } = "";
    public string Notes { get; set; } = "";
    public NutritionSnapshot? Nutrition { get; set; }
    public List<FoodMatch> Matches { get; set; } = new();
}
