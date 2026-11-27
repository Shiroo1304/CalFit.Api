using CalFit.Api.DTOs;
using CalFit.Api.Services;
using Microsoft.AspNetCore.Mvc;


namespace CalFit.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AuthController : ControllerBase
    {
        public readonly UserService _userService;
        private readonly TokenService _tokenService;

        public AuthController(UserService userService, TokenService tokenService)
        {
            _userService = userService;
            _tokenService = tokenService;
        }

        //POST api/auth/register
        [HttpPost("register")]
        public IActionResult Register(RegisterRequest request)
        {
            try
            {
                var user = _userService.Register(request);
                return Ok(new
                {
                    message = "Account created successfully",
                    user = new
                    {
                        user.Id,
                        user.Name,
                        user.Email,
                        user.CalorieGoal,
                        user.ProteinGoal,
                        user.CarbsGoal,
                        user.FatGoal,
                        user.CreatedAt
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
        //POST api/auth/login
        [HttpPost("login")]
        public IActionResult Login(LoginRequest request)
        {
            var user = _userService.Login(request);
            if (user == null)
            {
                return Unauthorized(new
                {
                    message = "Invalid email or password"
                });
            }
            var token = _tokenService.CreateToken(user);
            return Ok(new
            {
                message = "Login successful",
                token = token,
                user = new
                {
                    user.Id,
                    user.Name,
                    user.Email,
                    user.CalorieGoal,
                    user.ProteinGoal,
                    user.FatGoal
                }
            });
        }
    }
}

