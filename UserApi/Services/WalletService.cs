using UserApi.Core.Errors;
using UserApi.Core.Exceptions;
using UserApi.Core.Interfaces;
using UserApi.Core.Models;

public class WalletService : IWalletService
{
    private readonly IWalletRepository _walletRepository;

    public WalletService(IWalletRepository walletRepository)
    {
        _walletRepository = walletRepository;
    }

    public async Task<Wallet> GetWalletByUserIdAsync(string userId)
    {
        if (string.IsNullOrWhiteSpace(userId))
            throw new BusinessException(AuthErrors.UserNotFound);

        var wallet = await _walletRepository.GetWalletByUserIdAsync(userId);

        if (wallet is null)
            throw new BusinessException(WalletErrors.NotFound);

        return wallet;
    }
}