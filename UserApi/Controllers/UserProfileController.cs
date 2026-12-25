using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using UserApi.Core.Models;
using UserApi.Core.Models.DTOs;

namespace UserApi.Controllers;

[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
[ApiController]
[Route("api/[controller]")]
public class UserProfileController : ControllerBase
{
    private readonly IUserRepository _userRepository;

    public UserProfileController(IUserRepository userRepository)
    {
        _userRepository = userRepository;
    }

    [HttpGet]
    public async Task<IActionResult> GetProfile()
    {
        var user = await GetCurrentUserAsync();
        if (user == null)
            return NotFound(new ApiErrorResponse { Code = "PROFILE_NOT_FOUND", Message = "PROFILE_NOT_FOUND" });

        return Ok(MapProfile(user));
    }

    [HttpPut]
    public async Task<IActionResult> UpdateProfile([FromBody] UserProfileDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.FirstName) || string.IsNullOrWhiteSpace(dto.LastName))
        {
            return BadRequest(new ApiErrorResponse
            {
                Code = "PROFILE_VALIDATION_FAILED",
                Message = "PROFILE_VALIDATION_FAILED",
            });
        }

        if (!string.IsNullOrWhiteSpace(dto.Email) && !dto.Email.Contains('@'))
        {
            return BadRequest(new ApiErrorResponse
            {
                Code = "PROFILE_VALIDATION_FAILED",
                Message = "PROFILE_VALIDATION_FAILED",
            });
        }

        var user = await GetCurrentUserAsync();
        if (user == null)
            return NotFound(new ApiErrorResponse { Code = "PROFILE_NOT_FOUND", Message = "PROFILE_NOT_FOUND" });

        user.FirstName = dto.FirstName.Trim();
        user.LastName = dto.LastName.Trim();
        user.ReferralCode = dto.ReferralCode?.Trim();
        if (!string.IsNullOrWhiteSpace(dto.Email))
            user.Email = dto.Email.Trim();

        var updated = await _userRepository.UpdateUserProfileAsync(user);
        if (!updated)
        {
            return StatusCode(500, new ApiErrorResponse
            {
                Code = "PROFILE_UPDATE_FAILED",
                Message = "PROFILE_UPDATE_FAILED",
            });
        }

        return Ok(MapProfile(user));
    }

    private async Task<ApplicationUser?> GetCurrentUserAsync()
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrWhiteSpace(userId)) return null;
        return await _userRepository.GetUserByIdAsync(userId);
    }

    private static UserProfileDto MapProfile(ApplicationUser user) => new()
    {
        FirstName = user.FirstName ?? "",
        LastName = user.LastName ?? "",
        PhoneNumber = user.PhoneNumber ?? "",
        Email = user.Email,
        ReferralCode = user.ReferralCode,
    };
}
