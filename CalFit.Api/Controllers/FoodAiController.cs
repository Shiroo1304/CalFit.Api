
using CalFit.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CalFit.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/ai")]
public class FoodAiController : ControllerBase
{
    private readonly FoodAiService _foodAi;
    private readonly UsdaFoodService _usda;
    private readonly ILogger<FoodAiController>? _logger;

    public FoodAiController(FoodAiService foodAi, UsdaFoodService usda, ILogger<FoodAiController>? logger = null)
    {
        _foodAi = foodAi; _usda = usda; _logger = logger;
    }

    [HttpPost("analyze-food")]
    [RequestSizeLimit(10 * 1024 * 1024)]
    public async Task<IActionResult> AnalyzeFood(
        [FromForm] IFormFile image,
        [FromForm] double? weightGrams, CancellationToken cancellationToken)
    {
        string? owner = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrWhiteSpace(owner)) return Unauthorized();
        if (image == null || image.Length == 0)
            return BadRequest("Please upload a food image.");

        if (image.Length > 10 * 1024 * 1024)
            return BadRequest("Image must be 10 MB or smaller.");

        string mimeType = image.ContentType.ToLowerInvariant();

        if (mimeType != "image/jpeg" &&
            mimeType != "image/png" &&
            mimeType != "image/webp")
        {
            return BadRequest(
                "Only JPEG, PNG, and WebP images are supported.");
        }

        if (!weightGrams.HasValue ||
            (!double.IsFinite(weightGrams.Value) ||
             weightGrams.Value <= 0 ||
             weightGrams.Value > 10000))
        {
            return BadRequest("Invalid food weight.");
        }

        await using var stream = new MemoryStream();
        await image.CopyToAsync(stream, cancellationToken);

        try
        {
            var result = await _foodAi.AnalyzeAsync(
                stream.ToArray(),
                mimeType,
                weightGrams, cancellationToken, owner);

            if (!result.IsFood)
                return UnprocessableEntity(
                    "The image does not appear to contain food.");

            return Ok(result);
        }
        catch (InvalidDataException ex)
        { _logger?.LogWarning("Food identification/reference data rejected: {Reason}", ex.Message); return StatusCode(502, ex.Message); }
        catch (KeyNotFoundException ex) { return UnprocessableEntity(ex.Message); }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (OperationCanceledException) { return StatusCode(504, "Nutrition provider timed out."); }
        catch (InvalidOperationException) { return StatusCode(503, "Nutrition provider is not configured."); }
        catch (FoodProviderRateLimitException ex)
        {
            if (ex.RetrySeconds is int seconds) Response.Headers.RetryAfter = seconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
            return StatusCode(503, ex.UserMessage);
        }
        catch (HttpRequestException)
        {
            return StatusCode(502,
                "Food analysis provider is unavailable.");
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Food analysis failed after request submission.");
            return StatusCode(500,
                "Unable to analyze this image.");
        }
    }
    [HttpGet("foods")]
    public async Task<IActionResult> Search([FromQuery] string query, CancellationToken ct)
    {
        try { return Ok(await _usda.SearchAsync(query, ct)); }
        catch (ArgumentException ex) { return BadRequest(ex.Message); }
        catch (HttpRequestException) { return StatusCode(502, "USDA is unavailable."); }
        catch (InvalidOperationException) { return StatusCode(503, "USDA is not configured."); }
    }
    [HttpGet("nutrition/{fdcId:int}")]
    public async Task<IActionResult> Nutrition(int fdcId, [FromQuery] double weightGrams, CancellationToken ct)
    {
        try { return Ok((await _usda.GetAsync(fdcId, ct)).Scale(weightGrams)); }
        catch (ArgumentException ex) { return BadRequest(ex.Message); }
        catch (InvalidDataException ex) { return UnprocessableEntity(ex.Message); }
        catch (HttpRequestException) { return StatusCode(502, "USDA is unavailable."); }
        catch (InvalidOperationException) { return StatusCode(503, "USDA is not configured."); }
    }
}
