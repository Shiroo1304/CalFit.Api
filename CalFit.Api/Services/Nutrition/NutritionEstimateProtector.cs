using CalFit.Api.Models;
using Microsoft.AspNetCore.DataProtection;
using System.Text.Json;
namespace CalFit.Api.Services;

// Keeps the model estimate server-authenticated; meal POSTs cannot substitute fabricated totals.
public sealed class NutritionEstimateProtector(IDataProtectionProvider provider)
{
    private sealed record Ticket(DateTimeOffset ExpiresAt, NutritionSnapshot Reference);
    public string Issue(NutritionSnapshot reference, string owner)
        => provider.CreateProtector("CalFit.GroqNutrition.v1", owner).Protect(JsonSerializer.Serialize(
            new Ticket(DateTimeOffset.UtcNow.AddHours(1), reference with { AnalysisToken = null })));
    public NutritionSnapshot Read(string token, string owner, bool requireFresh)
    {
        Ticket? ticket;
        try { ticket = JsonSerializer.Deserialize<Ticket>(provider.CreateProtector("CalFit.GroqNutrition.v1", owner).Unprotect(token)); }
        catch (Exception ex) when (ex is System.Security.Cryptography.CryptographicException or JsonException or FormatException)
        { throw new ArgumentException("Invalid analysis reference. Analyze the photo again."); }
        if (ticket == null || ticket.Reference.Source != "Groq Vision" || string.IsNullOrWhiteSpace(ticket.Reference.EstimateId))
            throw new ArgumentException("Invalid analysis reference.");
        if (requireFresh && ticket.ExpiresAt < DateTimeOffset.UtcNow) throw new ArgumentException("The analysis reference expired. Analyze the photo again.");
        return ticket.Reference;
    }
}
