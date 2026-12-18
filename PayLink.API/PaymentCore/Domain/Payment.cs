
namespace PayLink.API.PaymentCore.Domain;

public class Payment
{
    private IPaymentState _state;

    public Guid Id { get; private set; }
    public Guid CustomerId { get; private set; }
    public Guid BillerId { get; private set; }
    public Guid ServiceId { get; private set; }
    public Guid? AgentId { get; private set; }

    public string BillerCode { get; private set; } = string.Empty;
    public string CustomerContact { get; private set; } = string.Empty;

    public decimal Amount { get; private set; }
    public decimal FeeAmount { get; private set; }
    public decimal TotalAmount { get; private set; }

    public string Currency { get; private set; }
    public string? BillerReference { get; private set; }
    public string? FailureReason { get; private set; }

    public PaymentStatus Status => _state.Status;
    public DateTime CreatedAt { get; private set; }

    public Payment(decimal amount, string currency)
    {
        if (amount <= 0)
            throw new ArgumentException(
                "Amount must be greater than zero.",
                nameof(amount));

        if (string.IsNullOrWhiteSpace(currency))
            throw new ArgumentException(
                "Currency is required.",
                nameof(currency));

        Id = Guid.NewGuid();
        Amount = amount;
        TotalAmount = amount;
        Currency = currency.Trim().ToUpperInvariant();
        CreatedAt = DateTime.UtcNow;
        _state = new InitiatedState();
    }

    public Payment(
        Guid customerId,
        Guid billerId,
        Guid serviceId,
        Guid? agentId,
        string billerCode,
        decimal amount,
        decimal feeAmount,
        string currency,
        string customerContact,
        Guid? paymentId = null)
        : this(amount, currency)
    {
        if (customerId == Guid.Empty)
            throw new ArgumentException("Customer ID is required.");

        if (billerId == Guid.Empty)
            throw new ArgumentException("Biller ID is required.");

        if (serviceId == Guid.Empty)
            throw new ArgumentException("Service ID is required.");

        if (string.IsNullOrWhiteSpace(billerCode))
            throw new ArgumentException("Biller code is required.");

        if (feeAmount < 0)
            throw new ArgumentException("Fee amount cannot be negative.");

        if (paymentId.HasValue && paymentId.Value == Guid.Empty)
            throw new ArgumentException("Payment ID cannot be empty.");

        CustomerId = customerId;
        BillerId = billerId;
        ServiceId = serviceId;
        AgentId = agentId;
        BillerCode = billerCode.Trim().ToUpperInvariant();
        FeeAmount = feeAmount;
        TotalAmount = amount + feeAmount;
        CustomerContact = customerContact?.Trim() ?? string.Empty;

        if (paymentId.HasValue)
            Id = paymentId.Value;
    }

    // Backward-compatible constructor for the main branch.
    public Payment(
        Guid customerId,
        Guid serviceId,
        string billerCode,
        decimal amount,
        decimal feeAmount,
        decimal totalAmount,
        string currency,
        Guid? paymentId = null)
        : this(
            customerId,
            Guid.Empty,
            serviceId,
            null,
            billerCode,
            amount,
            feeAmount,
            currency,
            string.Empty,
            paymentId)
    {
        if (totalAmount != amount + feeAmount)
            throw new ArgumentException(
                "Total amount must equal amount plus fee.",
                nameof(totalAmount));
    }

    public void TransitionTo(PaymentStatus newStatus)
    {
        _state = _state.TransitionTo(newStatus);
    }

    public void SetBillerReference(string? reference)
    {
        if (!string.IsNullOrWhiteSpace(reference))
            BillerReference = reference.Trim();
    }

    public void SetFailureReason(string? failureReason)
    {
        if (!string.IsNullOrWhiteSpace(failureReason))
            FailureReason = failureReason.Trim();
    }

    // Restore legacy payment records.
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

    // Restore PaymentCore records with full context.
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
            throw new ArgumentException(
                "Amount must be greater than zero.");

        if (string.IsNullOrWhiteSpace(currency))
            throw new ArgumentException("Currency is required.");

        if (feeAmount < 0)
            throw new ArgumentException(
                "Fee amount cannot be negative.");

        var payment = new Payment(amount, currency)
        {
            Id = id,
            CreatedAt = createdAt,
            CustomerId = customerId,
            BillerId = billerId,
            ServiceId = serviceId,
            AgentId = agentId,
            BillerCode = billerCode?.Trim() ?? string.Empty,
            FeeAmount = feeAmount,
            TotalAmount = amount + feeAmount,
            CustomerContact = customerContact?.Trim() ?? string.Empty,
            BillerReference = billerReference,
            FailureReason = failureReason,
            _state = CreateState(status)
        };

        return payment;
    }

    // Backward-compatible Restore overload for main branch.
    public static Payment Restore(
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
        if (totalAmount != amount + feeAmount)
            throw new ArgumentException(
                "Total amount must equal amount plus fee.");

        var payment = Restore(
            id,
            amount,
            currency,
            createdAt,
            status,
            customerId,
            Guid.Empty,
            serviceId,
            null,
            billerCode,
            feeAmount,
            string.Empty,
            billerReference,
            null);

        payment.TotalAmount = totalAmount;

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
