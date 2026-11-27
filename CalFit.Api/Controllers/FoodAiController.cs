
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

    public FoodAiController(FoodAiService foodAi)
    {
        _foodAi = foodAi;
    }

    [HttpPost("analyze-food")]
    [RequestSizeLimit(10 * 1024 * 1024)]
    public async Task<IActionResult> AnalyzeFood(
        [FromForm] IFormFile image,
        [FromForm] double? weightGrams)
    {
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

        if (weightGrams.HasValue &&
            (!double.IsFinite(weightGrams.Value) ||
             weightGrams.Value <= 0 ||
             weightGrams.Value > 10000))
        {
            return BadRequest("Invalid food weight.");
        }

        await using var stream = new MemoryStream();
        await image.CopyToAsync(stream);

        try
        {
            var result = await _foodAi.AnalyzeAsync(
                stream.ToArray(),
                mimeType,
                weightGrams);

            if (!result.IsFood)
                return UnprocessableEntity(
                    "The image does not appear to contain food.");

            return Ok(result);
        }
        catch (HttpRequestException)
        {
            return StatusCode(502,
                "Food analysis provider is unavailable.");
        }
        catch (Exception)
        {
            return StatusCode(500,
                "Unable to analyze this image.");
        }
    }
}
