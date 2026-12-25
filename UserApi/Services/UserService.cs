using UserApi.Core.Models;
using UserApi.Core.Models.DTOs;
using UserApi.Core.Interfaces.Auth;
using UserApi.Helpers;

public class UserService : IUserService
{
    private readonly IUserRepository _userRepository;
    private readonly IJwtHelper _jwtHelper;
    private readonly IWalletRepository _walletRepository;
    private readonly IOtpService _otpService;
    private readonly IAuthSessionService? _authSessions;

    public UserService(
        IUserRepository userRepository,
        IJwtHelper jwtHelper,
        IWalletRepository walletRepository,
        IOtpService otpService,
        IAuthSessionService? authSessions = null)
    {
        _userRepository = userRepository;
        _jwtHelper = jwtHelper;
        _walletRepository = walletRepository;
        _otpService = otpService;
        _authSessions = authSessions;
    }

    public async Task<AuthResult> RegisterUserAsync(UserRegistrationRequestDto userDto)
    {
        var existingUser = await _userRepository.GetUserByEmailAsync(userDto.Email);
        if (existingUser != null)
        {
            return new AuthResult
            {
                Result = false,
                ErrorCode = "EMAIL_ALREADY_REGISTERED",
                Errors = new List<string> { "Email already exists." }
            };
        }

        var existingPhoneUser = await _userRepository.GetUserByPhoneAsync(userDto.PhoneNumber);
        if (existingPhoneUser != null)
        {
            return new AuthResult
            {
                Result = false,
                ErrorCode = "PHONE_ALREADY_REGISTERED",
                Errors = new List<string> { "Phone number already exists." }
            };
        }

        var newUser = new ApplicationUser
        {
            Email = userDto.Email,
            UserName = userDto.Email,
            PhoneNumber = userDto.PhoneNumber
        };

        var isCreated = await _userRepository.CreateUserAsync(newUser, userDto.Password);
        if (!isCreated)
        {
            return new AuthResult
            {
                Result = false,
                ErrorCode = "REGISTRATION_FAILED",
                Errors = new List<string> { "Failed to register user." }
            };
        }

        var newWallet = new Wallet { UserId = newUser.Id };
        await _walletRepository.CreateWalletAsync(newWallet);

        var session = _authSessions is null
            ? null
            : await _authSessions.CreateAsync(newUser, []);
        var token = session?.AccessToken ?? _jwtHelper.GenerateJwtToken(newUser);
        return new AuthResult
        {
            Token = token,
            Email = userDto.Email,
            PhoneNumber = userDto.PhoneNumber,
            WalletId = newWallet.Id,
            WalletBalance = newWallet.Balance,
            Result = true,
            Success = true,
            RefreshToken = session?.RefreshToken,
            AccessTokenExpiresAtUtc = session?.AccessTokenExpiresAtUtc,
            RefreshTokenExpiresAtUtc = session?.RefreshTokenExpiresAtUtc,
            SessionId = session?.SessionId
        };
    }

    public async Task<AuthResult> LoginUserAsync(UserLoginRequestDto loginDto)
    {
        var user = await _userRepository.GetUserByEmailAsync(loginDto.Email);
        if (user == null || !await _userRepository.CheckPasswordAsync(user, loginDto.Password))
        {
            return new AuthResult
            {
                Result = false,
                ErrorCode = "INVALID_CREDENTIALS",
                Errors = new List<string> { "Invalid credentials." }
            };
        }

        var roles = await _userRepository.GetRolesAsync(user);
        var session = _authSessions is null
            ? null
            : await _authSessions.CreateAsync(user, roles);
        var token = session?.AccessToken ?? _jwtHelper.GenerateJwtToken(user, roles);
        var wallet = await _walletRepository.GetWalletByUserIdAsync(user.Id);

        return new AuthResult
        {
            Token = token,
            Email = user.Email ?? "",
            PhoneNumber = user.PhoneNumber ?? "",
            WalletId = wallet?.Id ?? user.WalletId,
            WalletBalance = wallet?.Balance ?? user.Wallet?.Balance ?? 0,
            Result = true,
            Success = true,
            RefreshToken = session?.RefreshToken,
            AccessTokenExpiresAtUtc = session?.AccessTokenExpiresAtUtc,
            RefreshTokenExpiresAtUtc = session?.RefreshTokenExpiresAtUtc,
            SessionId = session?.SessionId
        };
    }

    public async Task<ApplicationUser> GetUserByPhoneNumberAsync(string phoneNumber)
    {
        return await _userRepository.GetUserByPhoneAsync(phoneNumber);
    }

    public async Task<ApplicationUser> EnsureUserByPhoneAsync(string phoneNumber)
    {
        var existing = await _userRepository.GetUserByPhoneAsync(phoneNumber);
        if (existing != null)
        {
            return existing;
        }

        var newUser = new ApplicationUser
        {
            PhoneNumber = phoneNumber,
            UserName = phoneNumber,
            Email = $"{phoneNumber}@phone.icscore.local"
        };

        var password = $"{Guid.NewGuid():N}Aa1!";
        var isCreated = await _userRepository.CreateUserAsync(newUser, password);
        if (!isCreated)
        {
            throw new InvalidOperationException("CREATE_USER_FORBIDDEN");
        }

        var newWallet = new Wallet { UserId = newUser.Id };
        await _walletRepository.CreateWalletAsync(newWallet);
        return newUser;
    }

    public string GenerateJwtToken(ApplicationUser user)
    {
        return _jwtHelper.GenerateJwtToken(user);
    }

    public async Task<string> GenerateOtpAsync(string phoneNumber, string userId)
    {
        return await _otpService.GenerateOtpAsync(phoneNumber, userId);
    }

    public async Task<AuthResult> VerifyOtpAsync(string phoneNumber, string otp)
    {
        var user = await _userRepository.GetUserByPhoneAsync(phoneNumber);
        if (user == null)
        {
            return new AuthResult
            {
                Result = false,
                ErrorCode = "USER_NOT_FOUND",
                Errors = new List<string> { "User not found." }
            };
        }

        var verifyResult = await _otpService.VerifyOtpDetailedAsync(user.Id, otp);
        if (!verifyResult.IsValid)
        {
            var code = verifyResult.ErrorCode ?? "INVALID_OTP";
            return new AuthResult
            {
                Result = false,
                ErrorCode = code,
                Errors = new List<string> { code },
                Message = code
            };
        }

        return new AuthResult { Result = true, Success = true };
    }
}
