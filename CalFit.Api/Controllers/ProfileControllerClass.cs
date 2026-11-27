using CalFit.Api.DTOs;
using CalFit.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace CalFit.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class ProfileController : ControllerBase
    {
        private readonly UserService _userService;

        public ProfileController(UserService userService)
        {
            _userService = userService;
        }

        // GET: /api/profile
        [HttpGet]
        public IActionResult GetProfile()
        {
            var userIdClaim =
                User.FindFirst(ClaimTypes.NameIdentifier);

            if (userIdClaim == null ||
                !int.TryParse(userIdClaim.Value, out int userId))
            {
                return Unauthorized(new
                {
                    message = "Invalid user token."
                });
            }

            var user = _userService.GetById(userId);

            if (user == null)
            {
                return NotFound(new
                {
                    message = "User not found."
                });
            }

            return Ok(new
            {
                user.Id,
                user.Name,
                user.Email,
                user.HeightCm,
                user.WeightKg,
                user.CalorieGoal,
                user.ProteinGoal,
                user.CarbsGoal,
                user.FatGoal,
                user.CreatedAt
            });
        }

        // PUT: /api/profile
        [HttpPut]
        public IActionResult UpdateProfile(
            UpdateProfileRequest request)
        {
            var userIdClaim =
                User.FindFirst(ClaimTypes.NameIdentifier);

            if (userIdClaim == null ||
                !int.TryParse(userIdClaim.Value, out int userId))
            {
                return Unauthorized(new
                {
                    message = "Invalid user token."
                });
            }

            try
            {
                var user =
                    _userService.UpdateProfile(userId, request);

                if (user == null)
                {
                    return NotFound(new
                    {
                        message = "User not found."
                    });
                }

                return Ok(new
                {
                    message = "Profile updated successfully.",
                    user = new
                    {
                        user.Id,
                        user.Name,
                        user.Email,
                        user.CalorieGoal,
                        user.ProteinGoal,
                        user.CarbsGoal,
                        user.FatGoal
                    }
                });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new
                {
                    message = ex.Message
                });
            }
        }
    }
}