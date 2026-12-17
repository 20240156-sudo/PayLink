using PayLink.Wallet.Contracts;
using PayLink.Wallet.Domain;

namespace PayLink.Wallet.Infrastructure;

public class InMemoryWalletGateway : IWalletPaymentGateway
{
    private readonly Dictionary<Guid, WalletAccount> _wallets = new();
    private readonly Dictionary<string, Guid> _walletByPayment = new();
    private readonly Dictionary<Guid, Guid> _walletByCustomer = new();
    private readonly object _lock = new();


    public void SeedWallet(Guid walletId, decimal balance, Guid? customerId = null)
    {
        lock (_lock)
        {
            var wallet = new WalletAccount();
            if (balance > 0m) wallet.TopUp(balance, $"seed-{walletId}");
            _wallets[walletId] = wallet;
            if (customerId.HasValue) _walletByCustomer[customerId.Value] = walletId;
        }
    }

    public Task<Guid?> GetWalletIdAsync(Guid customerId)
    {
        lock (_lock)
        {
            return Task.FromResult(_walletByCustomer.TryGetValue(customerId, out var id) ? (Guid?)id : null);
        }
    }

    public Task<HoldResult> HoldFundsAsync(HoldRequest request)
    {
        lock (_lock)
        {
            if (_walletByPayment.ContainsKey(request.PaymentReference))
                return Task.FromResult(new HoldResult(HoldStatus.AlreadyHeld));

            if (!_wallets.TryGetValue(request.WalletId, out var wallet))
                return Task.FromResult(new HoldResult(HoldStatus.InsufficientFunds));

            try
            {
                wallet.Hold(request.TotalAmount, request.PaymentReference);
            }
            catch (InsufficientFundsException)
            {
                return Task.FromResult(new HoldResult(HoldStatus.InsufficientFunds));
            }

            _walletByPayment[request.PaymentReference] = request.WalletId;
            return Task.FromResult(new HoldResult(HoldStatus.Held));
        }
    }

    public Task<ReleaseResult> ReleaseHoldAsync(ReleaseRequest request)
    {
        lock (_lock)
        {
            if (!_walletByPayment.TryGetValue(request.PaymentReference, out var walletId))
                return Task.FromResult(new ReleaseResult(ReleaseStatus.NothingHeld, false));

            var released = _wallets[walletId].Release(request.PaymentReference);
            return Task.FromResult(released
                ? new ReleaseResult(ReleaseStatus.Released, true)
                : new ReleaseResult(ReleaseStatus.NothingHeld, false));
        }
    }

    public Task<SettleResult> SettleHoldAsync(SettleRequest request)
    {
        lock (_lock)
        {
            if (!_walletByPayment.TryGetValue(request.PaymentReference, out var walletId))
                return Task.FromResult(new SettleResult(SettleStatus.NothingHeld));

            var settled = _wallets[walletId].Settle(request.PaymentReference);
            return Task.FromResult(new SettleResult(settled ? SettleStatus.Settled : SettleStatus.NothingHeld));
        }
    }

    public Task<CommissionResult> CreditCommissionAsync(CommissionRequest request)
    {
        return Task.FromResult(new CommissionResult(CommissionStatus.NoCommission, 0m));
    }
}