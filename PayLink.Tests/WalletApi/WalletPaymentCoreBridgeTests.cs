using PayLink.API.WalletApi;
using PayLink.Wallet.Contracts;

namespace PayLink.Tests.WalletApi;

public class WalletPaymentCoreBridgeTests
{
    [Fact]
    public async Task EvaluateAsync_DelegatesToWalletFraudChecker()
    {
        var fraud = new FakeWalletFraudChecker(new FraudResult(true, null));
        var bridge = new WalletPaymentCoreBridge(
            fraud,
            new FakeWalletFeeCalculator(new FeeResult(2.50m, "Default")),
            new FakeWalletGateway());

        var customerId = Guid.NewGuid();
        var serviceId = Guid.NewGuid();
        var agentId = Guid.NewGuid();

        var result = await bridge.EvaluateAsync(
            customerId,
            serviceId,
            agentId,
            "idem-123",
            100m);

        Assert.True(result.IsApproved);
        Assert.Null(result.Reason);
        Assert.Equal("idem-123", fraud.LastRequest!.PaymentReference);
        Assert.Equal(customerId, fraud.LastRequest.CustomerId);
        Assert.Equal(agentId, fraud.LastRequest.AgentId);
        Assert.Equal(serviceId, fraud.LastRequest.ServiceId);
        Assert.Equal(100m, fraud.LastRequest.BillAmount);
    }

    [Fact]
    public async Task CalculateAsync_ReturnsFeeAndTotalAmount()
    {
        var fees = new FakeWalletFeeCalculator(new FeeResult(3.50m, "Water"));
        var bridge = new WalletPaymentCoreBridge(
            new FakeWalletFraudChecker(new FraudResult(true, null)),
            fees,
            new FakeWalletGateway());

        var billerId = Guid.NewGuid();
        var serviceId = Guid.NewGuid();

        var result = await bridge.CalculateAsync(billerId, serviceId, 100m);

        Assert.Equal(3.50m, result.FeeAmount);
        Assert.Equal(103.50m, result.TotalAmount);
        Assert.Equal(billerId, fees.LastRequest!.BillerId);
        Assert.Equal(serviceId, fees.LastRequest.ServiceId);
    }

    [Fact]
    public async Task HoldFundsAsync_WithNonEgpCurrency_ReturnsUnsupportedCurrency()
    {
        var wallet = new FakeWalletGateway();
        var bridge = new WalletPaymentCoreBridge(
            new FakeWalletFraudChecker(new FraudResult(true, null)),
            new FakeWalletFeeCalculator(new FeeResult(2.50m, "Default")),
            wallet);

        var result = await bridge.HoldFundsAsync(
            Guid.NewGuid(),
            Guid.NewGuid(),
            100m,
            "USD");

        Assert.False(result.Succeeded);
        Assert.Equal("UNSUPPORTED_CURRENCY", result.ErrorCode);
        Assert.False(wallet.HoldCalled);
    }

    [Fact]
    public async Task HoldFundsAsync_WhenWalletMissing_ReturnsWalletNotFound()
    {
        var wallet = new FakeWalletGateway { WalletIdToReturn = null };
        var bridge = new WalletPaymentCoreBridge(
            new FakeWalletFraudChecker(new FraudResult(true, null)),
            new FakeWalletFeeCalculator(new FeeResult(2.50m, "Default")),
            wallet);

        var result = await bridge.HoldFundsAsync(
            Guid.NewGuid(),
            Guid.NewGuid(),
            100m,
            "EGP");

        Assert.False(result.Succeeded);
        Assert.Equal("WALLET_NOT_FOUND", result.ErrorCode);
        Assert.False(wallet.HoldCalled);
    }

    [Fact]
    public async Task HoldReleaseAndSettle_MapWalletStatusesCorrectly()
    {
        var walletId = Guid.NewGuid();
        var paymentId = Guid.NewGuid();
        var wallet = new FakeWalletGateway { WalletIdToReturn = walletId };
        var bridge = new WalletPaymentCoreBridge(
            new FakeWalletFraudChecker(new FraudResult(true, null)),
            new FakeWalletFeeCalculator(new FeeResult(2.50m, "Default")),
            wallet);

        var hold = await bridge.HoldFundsAsync(Guid.NewGuid(), paymentId, 102.50m, "egp");
        var release = await bridge.ReleaseFundsAsync(paymentId, "AquaCo refused");
        var settle = await bridge.SettleFundsAsync(paymentId, 2.50m);

        Assert.True(hold.Succeeded);
        Assert.True(release.Succeeded);
        Assert.True(settle.Succeeded);
        Assert.Equal(walletId, wallet.LastHoldRequest!.WalletId);
        Assert.Equal("AquaCo refused", wallet.LastReleaseRequest!.Reason);
        Assert.Equal(2.50m, wallet.LastSettleRequest!.FeeAmount);
    }

    private sealed class FakeWalletFraudChecker(FraudResult result)
        : PayLink.Wallet.Contracts.IPaymentFraudChecker
    {
        public FraudCheckRequest? LastRequest { get; private set; }

        public Task<FraudResult> EvaluateAsync(FraudCheckRequest request)
        {
            LastRequest = request;
            return Task.FromResult(result);
        }

        public Task ReleaseReservationAsync(string paymentReference) => Task.CompletedTask;
    }

    private sealed class FakeWalletFeeCalculator(FeeResult result)
        : PayLink.Wallet.Contracts.IPaymentFeeCalculator
    {
        public FeeRequest? LastRequest { get; private set; }

        public Task<FeeResult> CalculateAsync(FeeRequest request)
        {
            LastRequest = request;
            return Task.FromResult(result);
        }
    }

    private sealed class FakeWalletGateway : PayLink.Wallet.Contracts.IWalletPaymentGateway
    {
        public Guid? WalletIdToReturn { get; set; } = Guid.NewGuid();
        public bool HoldCalled { get; private set; }
        public HoldRequest? LastHoldRequest { get; private set; }
        public ReleaseRequest? LastReleaseRequest { get; private set; }
        public SettleRequest? LastSettleRequest { get; private set; }

        public Task<Guid?> GetWalletIdAsync(Guid customerId) => Task.FromResult(WalletIdToReturn);

        public Task<HoldResult> HoldFundsAsync(HoldRequest request)
        {
            HoldCalled = true;
            LastHoldRequest = request;
            return Task.FromResult(new HoldResult(HoldStatus.Held));
        }

        public Task<ReleaseResult> ReleaseHoldAsync(ReleaseRequest request)
        {
            LastReleaseRequest = request;
            return Task.FromResult(new ReleaseResult(ReleaseStatus.Released, true));
        }

        public Task<SettleResult> SettleHoldAsync(SettleRequest request)
        {
            LastSettleRequest = request;
            return Task.FromResult(new SettleResult(SettleStatus.Settled));
        }

        public Task<CommissionResult> CreditCommissionAsync(CommissionRequest request)
            => Task.FromResult(new CommissionResult(CommissionStatus.NoCommission, 0m));
    }
}
