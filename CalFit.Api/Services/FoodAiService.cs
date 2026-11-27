
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace CalFit.Api.Services;

public class FoodAiService
{
    private readonly HttpClient _http;
    private readonly IConfiguration _configuration;

    public FoodAiService(
        HttpClient http,
        IConfiguration configuration)
    {
        _http = http;
        _configuration = configuration;
    }

    public async Task<FoodAnalysisResult> AnalyzeAsync(
        byte[] imageBytes,
        string mimeType,
        double? weightGrams = null)
    {
        string apiKey = _configuration["Groq:ApiKey"]
            ?? throw new InvalidOperationException(
                "Groq API key is not configured.");

        string model = _configuration["Groq:Model"]
            ?? "qwen/qwen3.8-27b";

        string imageUrl =
            $"data:{mimeType};base64,{Convert.ToBase64String(imageBytes)}";

        string weightInstruction = weightGrams.HasValue
            ? $"The food weighs {weightGrams.Value} grams. Use this weight."
            : "Estimate the portion weight from the image.";

        string prompt =
            "You are CalFit AI. Identify the food in this image, " +
            "including Filipino dishes. " +
            weightInstruction +
            " Estimate total calories, protein, carbs and fat. " +
            "Return ONLY valid JSON with these exact properties: " +
            "isFood (boolean), foodName (string), weightGrams (number), " +
            "calories (integer), proteinGrams (number), carbsGrams (number), " +
            "fatGrams (number), confidence (string), notes (string). " +
            "Do not include markdown formatting. " +
            "If the image contains no food, set isFood to false.";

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

        using var response = await _http.SendAsync(request);

        string responseJson =
            await response.Content.ReadAsStringAsync();

        if (!response.IsSuccessStatusCode)
        {
            Console.WriteLine(
                $"Groq error {(int)response.StatusCode}: {responseJson}");

            throw new HttpRequestException(
                $"Groq returned HTTP {(int)response.StatusCode}.");
        }

        using var document = JsonDocument.Parse(responseJson);

        string outputText = document.RootElement
            .GetProperty("choices")[0]
            .GetProperty("message")
            .GetProperty("content")
            .GetString()
            ?? throw new InvalidOperationException(
                "Groq returned an empty response.");

        var result = JsonSerializer.Deserialize<FoodAnalysisResult>(
            outputText,
            new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

        return result ??
            throw new InvalidOperationException(
                "Unable to read food analysis.");
    }
}

public class FoodAnalysisResult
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
}
