using System.Net.Http.Json;
using System.Text.Json;
using CalFit.Api.Models;
using Microsoft.Extensions.Caching.Memory;

namespace CalFit.Api.Services;

public sealed class UsdaFoodService(HttpClient http, IConfiguration config, IMemoryCache cache)
{
    private string Key => !string.IsNullOrWhiteSpace(config["Usda:ApiKey"]) ? config["Usda:ApiKey"]! : throw new InvalidOperationException("USDA API key is not configured.");
    public async Task<List<FoodMatch>> SearchAsync(string query, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(query) || query.Length > 200) throw new ArgumentException("Invalid food search.");
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.nal.usda.gov/fdc/v1/foods/search");
        request.Headers.Add("X-Api-Key", Key);
        request.Content = JsonContent.Create(new { query, dataType = new[] { "Foundation", "SR Legacy" }, pageSize = 5 });
        using var response = await http.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        return doc.RootElement.GetProperty("foods").EnumerateArray().Select(f => new FoodMatch(f.GetProperty("fdcId").GetInt32(),
            f.GetProperty("description").GetString() ?? "", f.GetProperty("dataType").GetString() ?? "")).ToList();
    }
    public async Task<NutritionSnapshot> GetAsync(int id, CancellationToken ct)
    {
        if (id <= 0) throw new ArgumentException("Invalid USDA food ID.");
        if (cache.TryGetValue<NutritionSnapshot>("usda:" + id, out var stored) && stored != null) return stored;
        using var request = new HttpRequestMessage(HttpMethod.Get, $"https://api.nal.usda.gov/fdc/v1/food/{id}");
        request.Headers.Add("X-Api-Key", Key);
        using var response = await http.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        var result = ParseReference(doc.RootElement);
        if (result.FdcId != id) throw new InvalidDataException("USDA returned a different food ID.");
        cache.Set("usda:" + id, result, TimeSpan.FromHours(24));
        return result;
    }
    // Foundation and SR Legacy amounts are per 100 g. Branded serving-size data are deliberately excluded.
    public static NutritionSnapshot ParseReference(JsonElement food)
    {
        string type = food.GetProperty("dataType").GetString() ?? "";
        if (type is not ("Foundation" or "SR Legacy")) throw new InvalidDataException("Use a USDA Foundation or SR Legacy food with per-100g values.");
        var values = new List<NutrientAmount>();
        foreach (var entry in food.GetProperty("foodNutrients").EnumerateArray())
        {
            if (!entry.TryGetProperty("nutrient", out var nutrient) || !nutrient.TryGetProperty("id", out var idNode)) continue;
            int id = idNode.GetInt32(); string unit = NormalizeUnit(nutrient.GetProperty("unitName").GetString() ?? "");
            double? value = entry.TryGetProperty("amount", out var amount) && amount.ValueKind == JsonValueKind.Number && amount.TryGetDouble(out var number) && double.IsFinite(number) && number >= 0 ? number : null;
            if (string.IsNullOrWhiteSpace(unit) || values.Any(n => n.Id == id && n.Unit == unit)) continue;
            values.Add(new(id, nutrient.GetProperty("name").GetString() ?? $"Nutrient {id}", unit, value));
        }
        // New USDA energy IDs: preserve originals and provide the legacy kcal identifier for existing dashboards.
        if (!values.Any(n => n.Id == 1008 && n.Unit.Equals("kcal", StringComparison.OrdinalIgnoreCase)))
        {
            var energy = values.FirstOrDefault(n => n.Id == 2048 && n.Unit.Equals("kcal", StringComparison.OrdinalIgnoreCase))
                ?? values.FirstOrDefault(n => n.Id == 2047 && n.Unit.Equals("kcal", StringComparison.OrdinalIgnoreCase));
            if (energy != null) values.Add(new(1008, "Energy (USDA Atwater)", "kcal", energy.Per100Grams));
        }
        foreach (var item in Required)
            if (!values.Any(n => n.Id == item.Id && n.Unit.Equals(item.Unit, StringComparison.OrdinalIgnoreCase))) values.Add(item);
        return new NutritionSnapshot { FdcId = food.GetProperty("fdcId").GetInt32(), Description = food.GetProperty("description").GetString() ?? "",
            DataType = type, Nutrients = values.OrderBy(n => n.Id).ThenBy(n => n.Unit).ToList() };
    }
    private static string NormalizeUnit(string unit) => unit.Trim().ToUpperInvariant() switch
    { "UG" or "ΜG" or "MCG" => "µg", "MG" => "mg", "G" => "g", "KCAL" => "kcal", "KJ" => "kJ", _ => unit.Trim() };
    public static IReadOnlyList<NutrientAmount> ExpectedNutrients => Required;
    private static readonly NutrientAmount[] Required =
    [new(1008,"Energy","kcal",null),new(1003,"Protein","g",null),new(1004,"Total fat","g",null),new(1005,"Carbohydrate","g",null),
     new(1079,"Fiber","g",null),new(2000,"Total sugars","g",null),new(1093,"Sodium","mg",null),new(1092,"Potassium","mg",null),
     new(1087,"Calcium","mg",null),new(1089,"Iron","mg",null),new(1090,"Magnesium","mg",null),new(1091,"Phosphorus","mg",null),
     new(1106,"Vitamin A, RAE","µg",null),new(1165,"Thiamin (B1)","mg",null),new(1166,"Riboflavin (B2)","mg",null),new(1167,"Niacin (B3)","mg",null),
     new(1170,"Pantothenic acid (B5)","mg",null),new(1175,"Vitamin B6","mg",null),new(1176,"Biotin (B7)","µg",null),new(1177,"Folate (B9)","µg",null),
     new(1178,"Vitamin B12","µg",null),new(1162,"Vitamin C","mg",null),new(1114,"Vitamin D","µg",null),new(1109,"Vitamin E","mg",null),new(1185,"Vitamin K","µg",null)];
}
