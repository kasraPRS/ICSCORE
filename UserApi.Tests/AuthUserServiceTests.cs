using System.Security.Claims;
using UserApi.Core.Interfaces;
using UserApi.Core.Models;
using UserApi.Core.Models.DTOs;
using UserApi.Helpers;

namespace UserApi.Tests;

public sealed class AuthUserServiceTests
{
    [Fact]
    public async Task RegisterUserAsync_WhenPhoneAlreadyExists_ReturnsErrorWithoutCreatingUserOrWallet()
    {
        var users = new FakeUserRepository
        {
            UserByPhone = new ApplicationUser
            {
                Id = "existing-user",
                Email = "existing@example.com",
                PhoneNumber = "09120000000"
            }
        };
        var wallets = new FakeWalletRepository();
        var service = new UserService(users, new FakeJwtHelper(), wallets, new FakeOtpService());

        var result = await service.RegisterUserAsync(new UserRegistrationRequestDto
        {
            Name = "New User",
            Email = "new@example.com",
            PhoneNumber = "09120000000",
            Password = "Password!123"
        });

        Assert.False(result.Result);
        Assert.Contains("Phone number already exists.", result.Errors ?? []);
        Assert.Empty(users.CreatedUsers);
        Assert.Empty(wallets.CreatedWallets);
    }

    [Fact]
    public async Task VerifyOtpHandler_WhenOtpValid_ReturnsWalletFromRepository()
    {
        var user = new ApplicationUser
        {
            Id = "otp-user",
            Email = "otp@example.com",
            PhoneNumber = "09121112222"
        };
        var wallet = new Wallet
        {
            Id = "wallet-otp-user",
            UserId = user.Id,
            Balance = 125000m
        };

        var users = new FakeUserRepository
        {
            UserByPhone = user,
            Roles = ["Customer"]
        };
        var wallets = new FakeWalletRepository
        {
            WalletByUserId = wallet
        };
        var handler = new VerifyOtpHandler(
            new FakeUserService(user, otpIsValid: true),
            new FakeJwtHelper(),
            wallets,
            users);

        var result = await handler.Handle(new VerifyOtpCommand(user.PhoneNumber!, "123456"), CancellationToken.None);

        Assert.True(result.Result);
        Assert.Equal("jwt:otp-user:Customer", result.Token);
        Assert.Equal("wallet-otp-user", result.WalletId);
        Assert.Equal(125000m, result.WalletBalance);
    }

    [Fact]
    public async Task VerifyOtpHandler_WhenOtpInvalid_DoesNotIssueTokenOrLoadWallet()
    {
        var user = new ApplicationUser
        {
            Id = "otp-user-invalid",
            Email = "otp-invalid@example.com",
            PhoneNumber = "09123334444"
        };
        var users = new FakeUserRepository { UserByPhone = user };
        var wallets = new FakeWalletRepository();
        var jwt = new FakeJwtHelper();
        var handler = new VerifyOtpHandler(
            new FakeUserService(user, otpIsValid: false),
            jwt,
            wallets,
            users);

        var result = await handler.Handle(new VerifyOtpCommand(user.PhoneNumber!, "000000"), CancellationToken.None);

        Assert.False(result.Result);
        Assert.Equal(0, jwt.GeneratedTokenCount);
        Assert.Equal(0, wallets.GetByUserIdCount);
    }

    private sealed class FakeUserRepository : IUserRepository
    {
        public ApplicationUser? UserByEmail { get; init; }
        public ApplicationUser? UserByPhone { get; init; }
        public IList<string> Roles { get; init; } = [];
        public List<ApplicationUser> CreatedUsers { get; } = [];

        public Task<ApplicationUser> GetUserByEmailAsync(string email) =>
            Task.FromResult(UserByEmail!);

        public Task<ApplicationUser> GetUserByPhoneAsync(string phoneNumber) =>
            Task.FromResult(UserByPhone!);

        public Task<ApplicationUser?> GetUserByIdAsync(string userId) =>
            Task.FromResult(UserByPhone?.Id == userId ? UserByPhone : null);

        public Task<bool> CreateUserAsync(ApplicationUser user, string password)
        {
            CreatedUsers.Add(user);
            user.Id = string.IsNullOrWhiteSpace(user.Id) ? "created-user" : user.Id;
            return Task.FromResult(true);
        }

        public Task<bool> CheckPasswordAsync(ApplicationUser user, string password) =>
            Task.FromResult(true);

        public Task<IList<string>> GetRolesAsync(ApplicationUser user) =>
            Task.FromResult(Roles);

        public Task<bool> UpdateUserProfileAsync(ApplicationUser user) =>
            Task.FromResult(true);
    }

    private sealed class FakeWalletRepository : IWalletRepository
    {
        public Wallet? WalletByUserId { get; init; }
        public List<Wallet> CreatedWallets { get; } = [];
        public int GetByUserIdCount { get; private set; }

        public Task CreateWalletAsync(Wallet wallet)
        {
            CreatedWallets.Add(wallet);
            return Task.CompletedTask;
        }

        public Task<Wallet> GetWalletByUserIdAsync(string userId)
        {
            GetByUserIdCount++;
            return Task.FromResult(WalletByUserId!);
        }
    }

    private sealed class FakeOtpService : IOtpService
    {
        public Task<string> GenerateOtpAsync(string phoneNumber, string userId) =>
            Task.FromResult("123456");

        public Task<bool> VerifyOtpAsync(string userId, string otp) =>
            Task.FromResult(true);

        public Task<OtpVerifyResult> VerifyOtpDetailedAsync(string userId, string otp) =>
            Task.FromResult(new OtpVerifyResult { IsValid = true });
    }

    private sealed class FakeUserService(ApplicationUser user, bool otpIsValid) : IUserService
    {
        public Task<AuthResult> RegisterUserAsync(UserRegistrationRequestDto userDto) =>
            Task.FromResult(new AuthResult { Result = true });

        public Task<AuthResult> LoginUserAsync(UserLoginRequestDto loginDto) =>
            Task.FromResult(new AuthResult { Result = true });

        public Task<ApplicationUser> GetUserByPhoneNumberAsync(string phoneNumber) =>
            Task.FromResult(user);

        public Task<ApplicationUser> EnsureUserByPhoneAsync(string phoneNumber) =>
            Task.FromResult(user);

        public string GenerateJwtToken(ApplicationUser applicationUser) =>
            $"jwt:{applicationUser.Id}";

        public Task<string> GenerateOtpAsync(string phoneNumber, string userId) =>
            Task.FromResult("123456");

        public Task<AuthResult> VerifyOtpAsync(string phoneNumber, string otp) =>
            Task.FromResult(new AuthResult { Result = otpIsValid });
    }

    private sealed class FakeJwtHelper : IJwtHelper
    {
        public int GeneratedTokenCount { get; private set; }

        public string GenerateJwtToken(ApplicationUser user, IEnumerable<string>? roles = null)
        {
            GeneratedTokenCount++;
            var roleSuffix = roles is null ? "" : $":{string.Join(",", roles)}";
            return $"jwt:{user.Id}{roleSuffix}";
        }

        public string GetUserIdFromToken(string token) => "user-id";

        public ClaimsPrincipal ValidateToken(string token) => new();
    }
}
