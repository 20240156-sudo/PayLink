namespace PayLink.API.PaymentCore.Domain;

public class Payment
{
    private IPaymentState _state;

    public Guid Id { get; private set; }
    public Guid CustomerId { get; private set; }
    public Guid ServiceId { get; private set; }
    public string BillerCode { get; private set; } = string.Empty;
    public decimal FeeAmount { get; private set; }
    public decimal TotalAmount { get; private set; }
    public string? BillerReference { get; private set; }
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

    public Payment(
        Guid customerId,
        Guid serviceId,
        string billerCode,
        decimal amount,
        decimal feeAmount,
        decimal totalAmount,
        string currency,
        Guid? paymentId = null) : this(amount, currency)
    {
        if (customerId == Guid.Empty) throw new ArgumentException("Customer ID is required.", nameof(customerId));
        if (serviceId == Guid.Empty) throw new ArgumentException("Service ID is required.", nameof(serviceId));
        if (string.IsNullOrWhiteSpace(billerCode)) throw new ArgumentException("Biller code is required.", nameof(billerCode));
        if (feeAmount < 0 || totalAmount != amount + feeAmount) throw new ArgumentOutOfRangeException(nameof(totalAmount));
        if (paymentId.HasValue && paymentId.Value != Guid.Empty) Id = paymentId.Value;
        CustomerId = customerId;
        ServiceId = serviceId;
        BillerCode = billerCode.Trim().ToUpperInvariant();
        FeeAmount = feeAmount;
        TotalAmount = totalAmount;
    }

    public void SetBillerReference(string? reference)
    {
        BillerReference = string.IsNullOrWhiteSpace(reference) ? null : reference.Trim();
    }

    private Payment(
        Guid id,
        Guid customerId,
        Guid serviceId,
        string billerCode,
        decimal amount,
        decimal feeAmount,
        decimal totalAmount,
        string? billerReference,
        string currency,
        DateTime createdAt,
        PaymentStatus status)
    {
        Id = id;
        CustomerId = customerId;
        ServiceId = serviceId;
        BillerCode = billerCode;
        FeeAmount = feeAmount;
        TotalAmount = totalAmount;
        BillerReference = billerReference;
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
        Guid id, decimal amount, string currency, DateTime createdAt, PaymentStatus status)
        => Restore(id, Guid.Empty, Guid.Empty, string.Empty, amount, 0m, amount, null, currency, createdAt, status);

    public static Payment Restore(
        Guid id, Guid customerId, Guid serviceId, string billerCode, decimal amount,
        decimal feeAmount, decimal totalAmount, string? billerReference, string currency,
        DateTime createdAt, PaymentStatus status)
    {
        if (id == Guid.Empty) throw new ArgumentException("Payment ID is required.");
        if (amount <= 0) throw new ArgumentException("Amount must be greater than zero.");
        if (string.IsNullOrWhiteSpace(currency)) throw new ArgumentException("Currency is required.");
        var payment = new Payment(amount, currency)
        {
            Id = id,
            CustomerId = customerId,
            ServiceId = serviceId,
            BillerCode = billerCode,
            FeeAmount = feeAmount,
            TotalAmount = totalAmount,
            BillerReference = billerReference,
            CreatedAt = createdAt,
            _state = CreateState(status)
        };
        return payment;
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
