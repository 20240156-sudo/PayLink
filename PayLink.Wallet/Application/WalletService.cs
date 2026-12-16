using PayLink.Wallet.Domain;

namespace PayLink.Wallet.Application;

public interface IWalletRepository
{
    WalletAccount? FindByCustomerId(Guid customerId);
    void Save(WalletAccount wallet);
}

public record TopUpResult(bool Success, string? Error, decimal Balance);

public class WalletService
{
    private readonly IWalletRepository _wallets;
    public WalletService(IWalletRepository wallets) => _wallets = wallets;

    public TopUpResult TopUp(Guid customerId, decimal amount, string operationId)
    {
        if (amount <= 0) return new TopUpResult(false, "INVALID_AMOUNT", 0);

        var wallet = _wallets.FindByCustomerId(customerId);
        if (wallet is null) return new TopUpResult(false, "WALLET_NOT_FOUND", 0);

        wallet.TopUp(amount, operationId);   // idempotent inside WalletAccount
        _wallets.Save(wallet);
        return new TopUpResult(true, null, wallet.Available);
    }

    public decimal? GetBalance(Guid customerId)
        => _wallets.FindByCustomerId(customerId)?.Available;

    // newest first
    public IReadOnlyList<LedgerEntry>? GetHistory(Guid customerId)
        => _wallets.FindByCustomerId(customerId)?.Entries.Reverse().ToList();
}