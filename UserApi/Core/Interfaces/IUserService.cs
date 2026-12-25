using UserApi.Core.Models;
using UserApi.Core.Models.DTOs;

public interface IUserService
{
    Task<AuthResult> RegisterUserAsync(UserRegistrationRequestDto userDto);
    Task<AuthResult> LoginUserAsync(UserLoginRequestDto loginDto);
    Task<ApplicationUser> GetUserByPhoneNumberAsync(string phoneNumber);
    Task<ApplicationUser> EnsureUserByPhoneAsync(string phoneNumber);
    string GenerateJwtToken(ApplicationUser user);
    Task<string> GenerateOtpAsync(string phoneNumber, string userId);
    Task<AuthResult> VerifyOtpAsync(string phoneNumber, string otp);
}
