using UserApi.Core.Models;

public interface IUserRepository
{
    Task<ApplicationUser> GetUserByEmailAsync(string email);
    Task<ApplicationUser> GetUserByPhoneAsync(string phoneNumber);
    Task<ApplicationUser?> GetUserByIdAsync(string userId);
    Task<bool> CreateUserAsync(ApplicationUser user, string password);
    Task<bool> CheckPasswordAsync(ApplicationUser user, string password);
    Task<bool> UpdateUserProfileAsync(ApplicationUser user);
    Task<IList<string>> GetRolesAsync(ApplicationUser user);
}
