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
    public Guid BillerId { get; private set; }
    public Guid ServiceId { get; private set; }
    public Guid? AgentId { get; private set; }
    public string BillerCode { get; private set; } = string.Empty;
    public decimal FeeAmount { get; private set; }
    public string CustomerContact { get; private set; } = string.Empty;
    public string? BillerReference { get; private set; }
    public string? FailureReason { get; private set; }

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
        decimal amount,
        string currency,
        Guid customerId,
        Guid billerId,
        Guid serviceId,
        Guid? agentId,
        string billerCode,
        decimal feeAmount,
        string customerContact)
        : this(amount, currency)
    {
        if (feeAmount < 0)
            throw new ArgumentException("Fee amount cannot be negative.");

        CustomerId = customerId;
        BillerId = billerId;
        ServiceId = serviceId;
        AgentId = agentId;
        BillerCode = billerCode?.Trim() ?? string.Empty;
        FeeAmount = feeAmount;
        CustomerContact = customerContact?.Trim() ?? string.Empty;
    }

    private Payment(
        Guid id,
        decimal amount,
        string currency,
        DateTime createdAt,
        PaymentStatus status,
        Guid customerId,
        Guid billerId,
        Guid serviceId,
        Guid? agentId,
        string billerCode,
        decimal feeAmount,
        string customerContact,
        string? billerReference,
        string? failureReason)
    {
        Id = id;
        Amount = amount;
        Currency = currency;
        CreatedAt = createdAt;
        _state = CreateState(status);
        CustomerId = customerId;
        BillerId = billerId;
        ServiceId = serviceId;
        AgentId = agentId;
        BillerCode = billerCode;
        FeeAmount = feeAmount;
        CustomerContact = customerContact;
        BillerReference = billerReference;
        FailureReason = failureReason;
    }

    public void TransitionTo(PaymentStatus newStatus)
    {
        _state = _state.TransitionTo(newStatus);
    }

    public void SetBillerReference(string? billerReference)
    {
        if (!string.IsNullOrWhiteSpace(billerReference))
            BillerReference = billerReference.Trim();
    }

    public void SetFailureReason(string? failureReason)
    {
        if (!string.IsNullOrWhiteSpace(failureReason))
            FailureReason = failureReason.Trim();
    }

    public static Payment Restore(
        Guid id,
        decimal amount,
        string currency,
        DateTime createdAt,
        PaymentStatus status)
    {
        return Restore(
            id,
            amount,
            currency,
            createdAt,
            status,
            Guid.Empty,
            Guid.Empty,
            Guid.Empty,
            null,
            string.Empty,
            0m,
            string.Empty,
            null,
            null);
    }

    public static Payment Restore(
        Guid id,
        decimal amount,
        string currency,
        DateTime createdAt,
        PaymentStatus status,
        Guid customerId,
        Guid billerId,
        Guid serviceId,
        Guid? agentId,
        string billerCode,
        decimal feeAmount,
        string customerContact,
        string? billerReference,
        string? failureReason)
    {
        if (id == Guid.Empty)
            throw new ArgumentException("Payment ID is required.");

        if (amount <= 0)
            throw new ArgumentException("Amount must be greater than zero.");

        if (string.IsNullOrWhiteSpace(currency))
            throw new ArgumentException("Currency is required.");

        if (feeAmount < 0)
            throw new ArgumentException("Fee amount cannot be negative.");

        return new Payment(
            id,
            amount,
            currency,
            createdAt,
            status,
            customerId,
            billerId,
            serviceId,
            agentId,
            billerCode ?? string.Empty,
            feeAmount,
            customerContact ?? string.Empty,
            billerReference,
            failureReason);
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
