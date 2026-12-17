namespace PayLink.API.PaymentCore.Domain;

public class Payment
{
    private IPaymentState _state;

    public Guid Id { get; private set; }
    public decimal Amount { get; private set; }
    public string Currency { get; private set; }
    public PaymentStatus Status => _state.Status;
    public DateTime CreatedAt { get; private set; }

    public Payment(decimal amount, string currency)
    {
        if (amount <= 0)
            throw new ArgumentException("Amount must be greater than zero.");

        if (string.IsNullOrWhiteSpace(currency))
            throw new ArgumentException("Currency is required.");

        Id = Guid.NewGuid();
        Amount = amount;
        Currency = currency;
        CreatedAt = DateTime.UtcNow;
        _state = new InitiatedState();
    }

    private Payment(
        Guid id,
        decimal amount,
        string currency,
        DateTime createdAt,
        PaymentStatus status)
    {
        Id = id;
        Amount = amount;
        Currency = currency;
        CreatedAt = createdAt;
        _state = CreateState(status);
    }

    public void TransitionTo(PaymentStatus newStatus)
    {
        _state = _state.TransitionTo(newStatus);
    }

    public static Payment Restore(
        Guid id,
        decimal amount,
        string currency,
        DateTime createdAt,
        PaymentStatus status)
    {
        if (id == Guid.Empty)
            throw new ArgumentException("Payment ID is required.");

        if (amount <= 0)
            throw new ArgumentException("Amount must be greater than zero.");

        if (string.IsNullOrWhiteSpace(currency))
            throw new ArgumentException("Currency is required.");

        return new Payment(id, amount, currency, createdAt, status);
    }

    private static IPaymentState CreateState(PaymentStatus status)
    {
        return status switch
        {
            PaymentStatus.Initiated => new InitiatedState(),
            PaymentStatus.FundsHeld => new FundsHeldState(),
            PaymentStatus.SentToBiller => new SentToBillerState(),
            PaymentStatus.Completed => new CompletedState(),
            PaymentStatus.Failed => new FailedState(),
            PaymentStatus.Unknown => new UnknownState(),
            PaymentStatus.Rejected => new RejectedState(),
            PaymentStatus.Refunded => new RefundedState(),
            _ => throw new ArgumentOutOfRangeException(nameof(status))
        };
    }
}
