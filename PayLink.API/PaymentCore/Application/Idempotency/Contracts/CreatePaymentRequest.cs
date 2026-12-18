namespace PayLink.API.PaymentCore.Application.Contracts;

public record CreatePaymentRequest(
    Guid CustomerId,
    string BillerCode,
    decimal Amount,
    string Currency,
    IReadOnlyDictionary<string, string> BillerParameters
)
{
    public Guid ServiceId { get; init; }

    public string CustomerContact { get; init; } = string.Empty;
}
