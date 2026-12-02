
using CalFit.Api.Models;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace CalFit.Api.Services;

public class FoodAiService
{
    private readonly HttpClient _http;
    private readonly IConfiguration _configuration;
    private readonly UsdaFoodService _usda;

    public FoodAiService(
        HttpClient http,
        IConfiguration configuration, UsdaFoodService usda)
    {
        _http = http; _usda = usda;
        _configuration = configuration;
    }

    public async Task<FoodAnalysisResult> AnalyzeAsync(
        byte[] imageBytes,
        string mimeType,
        double? weightGrams = null, CancellationToken cancellationToken = default)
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
        string prompt = "Identify the main food in this image, including Filipino dishes. Do not estimate weight or nutrients. " +
            "Return only valid JSON: isFood (boolean), foodName (string), searchQuery (short English USDA food description including cooked/raw preparation), confidence (string), notes (string). " +
            "For a mixed dish identify the closest whole-dish description and explain uncertainty. If not food, isFood=false.";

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


            throw new HttpRequestException(
                $"Groq returned HTTP {(int)response.StatusCode}.", null, response.StatusCode);
        }

        using var document = JsonDocument.Parse(responseJson);

        string outputText = document.RootElement
            .GetProperty("choices")[0]
            .GetProperty("message")
            .GetProperty("content")
            .GetString()
            ?? throw new InvalidOperationException(
                "Groq returned an empty response.");

        var result = JsonSerializer.Deserialize<FoodIdentification>(
            outputText,
            new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

        if (result == null) throw new InvalidDataException("Unable to read food identification.");
        if (!result.IsFood) return new FoodAnalysisResult { IsFood = false };
        var matches = await _usda.SearchAsync(string.IsNullOrWhiteSpace(result.SearchQuery) ? result.FoodName : result.SearchQuery, cancellationToken);
        if (matches.Count == 0) throw new KeyNotFoundException("No USDA reference found. Try a clearer image or a different food description.");
        var nutrition = (await _usda.GetAsync(matches[0].FdcId, cancellationToken)).Scale(weightGrams.Value);
        return new FoodAnalysisResult
        {
            IsFood = true, FoodName = result.FoodName, WeightGrams = weightGrams.Value, Confidence = result.Confidence,
            Notes = result.Notes, Nutrition = nutrition, Matches = matches,
            Calories = (int)Math.Round(nutrition.Value(1008, "kcal") ?? 0),
            ProteinGrams = nutrition.Value(1003, "g") ?? 0, CarbsGrams = nutrition.Value(1005, "g") ?? 0, FatGrams = nutrition.Value(1004, "g") ?? 0
        };
    }
}
public sealed class FoodIdentification
{
    public bool IsFood { get; set; }
    public string FoodName { get; set; } = "";
    public string SearchQuery { get; set; } = "";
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
