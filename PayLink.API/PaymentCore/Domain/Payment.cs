namespace PayLink.API.PaymentCore.Domain;

public class Payment
{
    private IPaymentState _state;

    public Guid Id { get; private set; }
    public decimal Amount { get; private set; }
    public string Currency { get; private set; }
    public PaymentStatus Status => _state.Status;
    public DateTime CreatedAt { get; private set; }
    public Guid CustomerId { get; private set; }
    public decimal FeeAmount { get; private set; }
    public string CustomerContact { get; private set; } = string.Empty;
    public string BillerCode { get; private set; } = string.Empty;
    public string IdempotencyKey { get; private set; } = string.Empty;
    public bool BillerSubmitted { get; private set; }

    public Payment(decimal amount, string currency) : this(amount, currency, Guid.Empty, 0m, string.Empty, string.Empty, string.Empty) { }

    public Payment(decimal amount, string currency, Guid customerId, decimal feeAmount, string customerContact, string billerCode, string idempotencyKey)
    {
        if (amount <= 0)
            throw new ArgumentException("Amount must be greater than zero.");

        if (string.IsNullOrWhiteSpace(currency))
            throw new ArgumentException("Currency is required.");

        Id = Guid.NewGuid();
        Amount = amount;
        Currency = currency;
        if (feeAmount < 0m) throw new ArgumentOutOfRangeException(nameof(feeAmount));
        CreatedAt = DateTime.UtcNow;
        CustomerId = customerId;
        FeeAmount = feeAmount;
        CustomerContact = customerContact ?? string.Empty;
        BillerCode = billerCode ?? string.Empty;
        IdempotencyKey = idempotencyKey ?? string.Empty;
        _state = new InitiatedState();
    }

    private Payment(
        Guid id,
        decimal amount,
        string currency,
        DateTime createdAt,
        PaymentStatus status,
        Guid customerId = default,
        decimal feeAmount = 0m,
        string? customerContact = null,
        string? billerCode = null,
        string? idempotencyKey = null,
        bool billerSubmitted = false)
    {
        Id = id;
        Amount = amount;
        Currency = currency;
        CreatedAt = createdAt;
        CustomerId = customerId;
        FeeAmount = feeAmount;
        CustomerContact = customerContact ?? string.Empty;
        BillerCode = billerCode ?? string.Empty;
        IdempotencyKey = idempotencyKey ?? string.Empty;
        BillerSubmitted = billerSubmitted;
        _state = CreateState(status);
    }

    public void TransitionTo(PaymentStatus newStatus)
    {
        _state = _state.TransitionTo(newStatus);
    }

    public void MarkBillerSubmitted() => BillerSubmitted = true;

    public static Payment Restore(
        Guid id,
        decimal amount,
        string currency,
        DateTime createdAt,
        PaymentStatus status,
        Guid customerId = default,
        decimal feeAmount = 0m,
        string? customerContact = null,
        string? billerCode = null,
        string? idempotencyKey = null,
        bool billerSubmitted = false)
    {
        if (id == Guid.Empty)
            throw new ArgumentException("Payment ID is required.");

        if (amount <= 0)
            throw new ArgumentException("Amount must be greater than zero.");

        if (string.IsNullOrWhiteSpace(currency))
            throw new ArgumentException("Currency is required.");

        return new Payment(id, amount, currency, createdAt, status, customerId, feeAmount, customerContact, billerCode, idempotencyKey, billerSubmitted);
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
