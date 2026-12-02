
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using CalFit.Api.Services;
using CalFit.Api.Models;
using CalFit.Api.DTOs;
using System.Security.Claims;

namespace CalFit.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class MealsController : ControllerBase
{
    private readonly MealService _mealService;
    private readonly UserService _userService;

    public MealsController(
        MealService mealService,
        UserService userService)
    {
        _mealService = mealService;
        _userService = userService;
    }

    private int? GetCurrentUserId()
    {
        var claim = User.FindFirst(
            ClaimTypes.NameIdentifier);

        return int.TryParse(claim?.Value, out int userId)
            ? userId
            : null;
    }

    // GET /api/meals
    // GET /api/meals?date=2026-10-13&offsetMinutes=480
    [HttpGet]
    public ActionResult<List<Meal>> GetUserMeals(
        [FromQuery] DateOnly? date,
        [FromQuery] int offsetMinutes = 480)
    {
        int? userId = GetCurrentUserId();

        if (userId == null)
            return Unauthorized(new
            {
                message = "Invalid user token."
            });

        if (_userService.GetById(userId.Value) == null)
            return NotFound(new
            {
                message = "User not found."
            });

        if (offsetMinutes < -840 || offsetMinutes > 840)
            return BadRequest(new
            {
                message = "Invalid timezone offset."
            });

        DateOnly selectedDate = date ??
            DateOnly.FromDateTime(
                DateTime.UtcNow.AddMinutes(offsetMinutes));

        var meals = _mealService.GetByDate(
            userId.Value,
            selectedDate,
            offsetMinutes);

        return Ok(meals);
    }

    // POST /api/meals
    [HttpPost]
    public async Task<ActionResult<Meal>> AddMeal(
        [FromBody] CreateMealRequest request, CancellationToken cancellationToken)
    {
        int? userId = GetCurrentUserId();

        if (userId == null)
            return Unauthorized(new
            {
                message = "Invalid user token."
            });

        if (_userService.GetById(userId.Value) == null)
            return NotFound(new
            {
                message = "User not found."
            });

        if (request == null)
            return BadRequest(new
            {
                message = "Meal data is required."
            });

        try
        {
            var meal = await _mealService.AddAsync(
                request,
                userId.Value, cancellationToken);

            return Ok(meal);
        }
        catch (ScanConflictException ex) { return Conflict(new { message = ex.Message }); }
        catch (InvalidOperationException) { return StatusCode(503, "USDA is not configured."); }
        catch (InvalidDataException ex) { return UnprocessableEntity(ex.Message); }
        catch (HttpRequestException) { return StatusCode(502, "USDA reference is unavailable. Meal was not saved."); }
        catch (ArgumentException ex)
        {
            return BadRequest(new
            {
                message = ex.Message
            });
        }
    }

    // GET /api/meals/all
    [HttpGet("all")]
    public IActionResult GetAll()
    {
        int? userId = GetCurrentUserId();

        if (userId == null)
            return Unauthorized();

        if (_userService.GetById(userId.Value) == null)
            return NotFound();

        return Ok(_mealService.GetAll(userId.Value));
    }

    // DELETE /api/meals/5
    [HttpDelete("{id:int}")]
    public IActionResult DeleteMeal(int id)
    {
        int? userId = GetCurrentUserId();

        if (userId == null)
            return Unauthorized();

        if (_userService.GetById(userId.Value) == null)
            return NotFound();

        bool deleted = _mealService.Delete(
            id,
            userId.Value);

        if (!deleted)
            return NotFound(new
            {
                message = "Meal not found."
            });

        return NoContent();
    }
}
