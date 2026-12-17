
using PayLink.API.PaymentCore.Application.Idempotency;

namespace PayLink.Tests.PaymentCore.Application.Idempotency;

public class RequestFingerprintTests
{
    private sealed record PaymentRequest(
        decimal Amount,
        string Currency,
        string BillerCode);

    [Fact]
    public void Create_WithSameRequest_ShouldReturnSameHash()
    {
        var first = new PaymentRequest(200m, "EGP", "BILLER-01");
        var second = new PaymentRequest(200m, "EGP", "BILLER-01");

        var firstHash = RequestFingerprint.Create(first);
        var secondHash = RequestFingerprint.Create(second);

        Assert.Equal(firstHash, secondHash);
    }

    [Fact]
    public void Create_WithDifferentRequest_ShouldReturnDifferentHash()
    {
        var first = new PaymentRequest(200m, "EGP", "BILLER-01");
        var second = new PaymentRequest(500m, "EGP", "BILLER-01");

        Assert.NotEqual(
            RequestFingerprint.Create(first),
            RequestFingerprint.Create(second));
    }

    [Fact]
    public void Create_ShouldReturnSha256HexHash()
    {
        var request = new PaymentRequest(200m, "EGP", "BILLER-01");

        var hash = RequestFingerprint.Create(request);

        Assert.Equal(64, hash.Length);
        Assert.Matches("^[0-9A-F]{64}$", hash);
    }

    [Fact]
    public void Create_WithNull_ShouldThrowArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(
            () => RequestFingerprint.Create(null!));
    }

    [Fact]
    public void Create_WithStringRequest_ShouldReturnConsistentHash()
    {
        var firstHash = RequestFingerprint.Create("payment-request");
        var secondHash = RequestFingerprint.Create("payment-request");

        Assert.Equal(firstHash, secondHash);
    }
}
