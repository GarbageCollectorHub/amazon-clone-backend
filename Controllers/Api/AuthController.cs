using AMZN.DTOs.Auth;
using AMZN.Services.Auth;
using AMZN.Extensions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using System.Security.Claims;

namespace AMZN.Controllers.Api
{
    [Route("api/auth")]
    [ApiController]
    public class AuthController : ControllerBase
    {
        private readonly IAuthService _authService;
        
        public AuthController(IAuthService authService)
        {
            _authService = authService;
        }


        // POST api/auth/register
        [HttpPost("register")]
        [AllowAnonymous]
        [EnableRateLimiting(RateLimitingExtensions.RegistrationPolicy)]
        public async Task<ActionResult<AuthResponseDto>> Register([FromBody] RegisterRequestDto request)
        {

            AuthResponseDto response = await _authService.RegisterAsync(request);
            return StatusCode(StatusCodes.Status201Created, response);
        }


        // POST api/auth/login
        [HttpPost("login")]
        [AllowAnonymous]
        [EnableRateLimiting(RateLimitingExtensions.LoginPolicy)]
        public async Task<ActionResult<AuthResponseDto>> Login([FromBody]  LoginRequestDto request)
        {

            AuthResponseDto response = await _authService.LoginAsync(request);
            return Ok(response);
        }


        // POST api/auth/refresh
        [HttpPost("refresh")]
        [AllowAnonymous]
        [EnableRateLimiting(RateLimitingExtensions.RefreshPolicy)]
        public async Task<ActionResult<AuthResponseDto>> Refresh([FromBody] RefreshRequestDto request)
        {

            AuthResponseDto response = await _authService.RefreshAsync(request);
            return Ok(response);
        }


        // Шапке сайта достаточно данных из JWT. Актуальный профиль из БД отдаёт GET /api/account/profile.
        [HttpGet("me")]
        [Authorize]
        [EnableRateLimiting(RateLimitingExtensions.AccountApiPolicy)]
        public ActionResult<MeResponseDto> Me()
        {
            return Ok(new MeResponseDto
            {
                Id = User.GetRequiredUserId(),
                FirstName = User.FindFirstValue(ClaimTypes.GivenName),
                LastName = User.FindFirstValue(ClaimTypes.Surname),
                Email = User.GetRequiredClaim(ClaimTypes.Email),
                Role = User.GetRequiredClaim(ClaimTypes.Role)
            });
        }


    }
}
