namespace PayLink.API.PaymentCore.Domain;

public enum PaymentStatus
{
    Initiated,
    FundsHeld,
    SentToBiller,
    Completed,
    Failed,
    Unknown,
    Rejected,
    Refunded
}