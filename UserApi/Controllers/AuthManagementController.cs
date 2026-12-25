using MediatR;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using UserApi.Core.Errors;
using UserApi.Core.Exceptions;
using UserApi.Core.Interfaces.Auth;
using UserApi.Core.Models.DTOs;
using UserApi.Services.Cache;
using UserApi.Services.Security;

namespace UserApi.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AuthManagementController : ControllerBase
    {
        private readonly IMediator _mediator;
        private readonly IWebHostEnvironment _environment;
        private readonly IConfiguration _configuration;
        private readonly IAuthSessionService? _authSessions;
        private readonly IDistributedRateLimiter? _rateLimiter;
        private readonly CacheOptions? _cacheOptions;

        public AuthManagementController(
            IMediator mediator,
            IWebHostEnvironment environment,
            IConfiguration configuration,
            IAuthSessionService? authSessions = null,
            IDistributedRateLimiter? rateLimiter = null,
            Microsoft.Extensions.Options.IOptions<CacheOptions>? cacheOptions = null)
        {
            _mediator = mediator;
            _environment = environment;
            _configuration = configuration;
            _authSessions = authSessions;
            _rateLimiter = rateLimiter;
            _cacheOptions = cacheOptions?.Value;
        }

        [HttpPost("register")]
        public async Task<IActionResult> Register([FromBody] UserRegistrationRequestDto userDto)
        {
            var result = await _mediator.Send(new RegisterUserCommand(userDto));
            if (result.Result)
            {
                return Ok(result);
            }

            return BadRequest(new ApiErrorResponse
            {
                Code = result.ErrorCode ?? "REGISTRATION_FAILED",
                Message = result.Errors?.FirstOrDefault() ?? "Registration failed"
            });
        }

        [HttpPost("login/email")]
        public async Task<IActionResult> LoginWithEmail([FromBody] UserLoginRequestDto loginDto)
        {
            var result = await _mediator.Send(new LoginUserCommand(loginDto));
            if (result.Result)
            {
                return Ok(result);
            }

            return Unauthorized(new ApiErrorResponse
            {
                Code = result.ErrorCode ?? "INVALID_CREDENTIALS",
                Message = result.Errors?.FirstOrDefault() ?? "Invalid credentials"
            });
        }

        [HttpPost("login/phone/generate")]
        public async Task<IActionResult> GenerateOtp([FromBody] OtpRequestDto request, CancellationToken ct = default)
        {
            try
            {
                if (!await IsAllowedAsync("otp-generate", request.PhoneNumber, _cacheOptions?.OtpGenerateLimit ?? 5, ct))
                    return TooManyRequests();

                var otp = await _mediator.Send(new GenerateOtpCommand(request.PhoneNumber), ct);
                if (!_environment.IsProduction() && _configuration.GetValue<bool>("Auth:ExposeOtpInResponse"))
                {
                    return Ok(new { Message = "OTP generated", Otp = otp });
                }

                return Ok(new { Message = "OTP generated" });
            }
            catch (InvalidOperationException ex) when (ex.Message == "CREATE_USER_FORBIDDEN")
            {
                return StatusCode(403, new ApiErrorResponse
                {
                    Code = "CREATE_USER_FORBIDDEN",
                    Message = "CREATE_USER_FORBIDDEN"
                });
            }
            catch (Exception)
            {
                return StatusCode(500, new ApiErrorResponse
                {
                    Code = "OTP_SEND_FAILED",
                    Message = "OTP send failed"
                });
            }
        }

        [HttpPost("login/phone/verify")]
        public async Task<IActionResult> VerifyOtp([FromBody] OtpVerificationDto request, CancellationToken ct = default)
        {
            if (!await IsAllowedAsync("otp-verify", request.PhoneNumber, _cacheOptions?.OtpVerifyLimit ?? 10, ct))
                return TooManyRequests();

            var result = await _mediator.Send(new VerifyOtpCommand(request.PhoneNumber, request.OtpCode), ct);
            if (result.Result)
            {
                return Ok(result);
            }

            var code = result.ErrorCode ?? "INVALID_OTP";
            return BadRequest(new ApiErrorResponse { Code = code, Message = code });
        }

        [HttpPost("sessions/refresh")]
        [ProducesResponseType<AuthSessionTokenResponseDto>(StatusCodes.Status200OK)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
        public async Task<ActionResult<AuthSessionTokenResponseDto>> Refresh(
            [FromBody] RefreshSessionRequestDto request,
            CancellationToken ct)
        {
            return Ok(await Sessions.RotateAsync(request.RefreshToken, ct));
        }

        [HttpPost("sessions/logout")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<IActionResult> Logout(
            [FromBody] RevokeSessionRequestDto request,
            CancellationToken ct)
        {
            await Sessions.RevokeByTokenAsync(request.RefreshToken, "UserLogout", ct);
            return NoContent();
        }

        [HttpGet("sessions")]
        [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
        [ProducesResponseType<IReadOnlyList<AuthSessionSummaryDto>>(StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<AuthSessionSummaryDto>>> GetSessions(
            CancellationToken ct)
        {
            return Ok(await Sessions.ListForUserAsync(GetUserId(), ct));
        }

        [HttpDelete("sessions/{sessionId:guid}")]
        [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> RevokeSession(
            Guid sessionId,
            CancellationToken ct)
        {
            await Sessions.RevokeForUserAsync(sessionId, GetUserId(), "UserRevokedSession", ct);
            return NoContent();
        }

        [HttpDelete("sessions")]
        [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
        [ProducesResponseType<RevokeAllSessionsResponseDto>(StatusCodes.Status200OK)]
        public async Task<ActionResult<RevokeAllSessionsResponseDto>> RevokeAllSessions(
            CancellationToken ct)
        {
            var revoked = await Sessions.RevokeAllForUserAsync(GetUserId(), "UserRevokedAllSessions", ct);
            return Ok(new RevokeAllSessionsResponseDto(revoked));
        }

        private IAuthSessionService Sessions =>
            _authSessions ?? throw new InvalidOperationException("Auth session service is not configured.");

        private string GetUserId() =>
            User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? throw new BusinessException(AuthErrors.InvalidToken);

        private async Task<bool> IsAllowedAsync(string purpose, string subject, int limit, CancellationToken ct)
        {
            if (_rateLimiter is null)
                return true;

            var window = TimeSpan.FromSeconds(Math.Max(1, _cacheOptions?.RateLimitWindowSeconds ?? 60));
            return (await _rateLimiter.CheckAsync(purpose, subject, limit, window, ct)).Allowed;
        }

        private IActionResult TooManyRequests()
        {
            Response.Headers.RetryAfter = Math.Max(1, _cacheOptions?.RateLimitWindowSeconds ?? 60).ToString();
            return StatusCode(StatusCodes.Status429TooManyRequests, new ApiErrorResponse
            {
                Code = "RATE_LIMITED",
                Message = "Too many requests. Try again later."
            });
        }
    }
}
