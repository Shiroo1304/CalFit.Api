
using CalFit.Api.Models;
using CalFit.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace CalFit.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class DashboardController : ControllerBase
{
    private readonly DashboardService _dashboardService;

    public DashboardController(DashboardService dashboardService)
    {
        _dashboardService = dashboardService;
    }

    // Examples:
    // GET /api/dashboard
    // GET /api/dashboard?date=2026-10-13&offsetMinutes=480

    [HttpGet]
    public ActionResult<DashboardSummary> GetDashboard(
        [FromQuery] DateOnly? date,
        [FromQuery] int offsetMinutes = 480)
    {
        var claim = User.FindFirst(ClaimTypes.NameIdentifier);

        if (claim == null ||
            !int.TryParse(claim.Value, out int userId))
        {
            return Unauthorized(new
            {
                message = "Invalid user token."
            });
        }

        if (offsetMinutes < -840 || offsetMinutes > 840)
        {
            return BadRequest(new
            {
                message = "Invalid timezone offset."
            });
        }

        // Default to the user's current local date.
        DateOnly selectedDate = date ??
            DateOnly.FromDateTime(
                DateTime.UtcNow.AddMinutes(offsetMinutes));

        var summary = _dashboardService.GetDateSummary(
            userId,
            selectedDate,
            offsetMinutes);

        if (summary == null)
        {
            return NotFound(new
            {
                message = "User not found."
            });
        }

        return Ok(summary);
    }
}
