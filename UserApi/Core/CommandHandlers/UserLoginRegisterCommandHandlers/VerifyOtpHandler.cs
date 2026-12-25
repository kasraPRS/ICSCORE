using MediatR;
using UserApi.Core.Interfaces.Auth;
using UserApi.Core.Models;
using UserApi.Helpers;

public class VerifyOtpHandler : IRequestHandler<VerifyOtpCommand, AuthResult>
{
    private readonly IUserService _userService;
    private readonly IJwtHelper _jwtHelper;
    private readonly IUserRepository _userRepository;
    private readonly IWalletRepository _walletRepository;
    private readonly IAuthSessionService? _authSessions;

    public VerifyOtpHandler(
        IUserService userService,
        IJwtHelper jwtHelper,
        IWalletRepository walletRepository,
        IUserRepository userRepository,
        IAuthSessionService? authSessions = null)
    {
        _userService = userService;
        _jwtHelper = jwtHelper;
        _walletRepository = walletRepository;
        _userRepository = userRepository;
        _authSessions = authSessions;
    }

    public async Task<AuthResult> Handle(VerifyOtpCommand request, CancellationToken cancellationToken)
    {
        var authResult = await _userService.VerifyOtpAsync(request.PhoneNumber, request.Otp);
        if (!authResult.Result)
        {
            var code = authResult.ErrorCode ?? "INVALID_OTP";
            return new AuthResult
            {
                Result = false,
                ErrorCode = code,
                Message = code,
                Errors = authResult.Errors
            };
        }

        var user = await _userService.GetUserByPhoneNumberAsync(request.PhoneNumber);
        if (user == null)
        {
            return new AuthResult
            {
                Result = false,
                ErrorCode = "USER_NOT_FOUND",
                Message = "USER_NOT_FOUND",
                Errors = new List<string> { "USER_NOT_FOUND" }
            };
        }

        var roles = await _userRepository.GetRolesAsync(user);
        var session = _authSessions is null
            ? null
            : await _authSessions.CreateAsync(user, roles, cancellationToken);
        var token = session?.AccessToken ?? _jwtHelper.GenerateJwtToken(user, roles);
        var wallet = await _walletRepository.GetWalletByUserIdAsync(user.Id);

        return new AuthResult
        {
            Result = true,
            Success = true,
            Token = token,
            Email = user.Email ?? "",
            PhoneNumber = user.PhoneNumber ?? request.PhoneNumber,
            WalletId = wallet?.Id ?? user.WalletId,
            WalletBalance = wallet?.Balance ?? user.Wallet?.Balance ?? 0,
            RefreshToken = session?.RefreshToken,
            AccessTokenExpiresAtUtc = session?.AccessTokenExpiresAtUtc,
            RefreshTokenExpiresAtUtc = session?.RefreshTokenExpiresAtUtc,
            SessionId = session?.SessionId
        };
    }
}
