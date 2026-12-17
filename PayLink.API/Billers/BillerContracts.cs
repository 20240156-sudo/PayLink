namespace PayLink.API.Billers;

// What every biller adapter must offer. Payment Processing (Part A) only sees this
// interface and never knows which protocol the biller uses (Adapter pattern).
public enum BillerResultStatus { Confirmed, Accepted, Refused, Timeout }

public sealed record BillerResult(
    BillerResultStatus Status,
    string? BillerReference = null,
    string? ErrorCode = null,
    string? Reason = null);

public sealed record BillerPaymentRequest(
    string PaymentReference,        // unique reference sent to the biller
    string SubscriberIdentifier,    // e.g. meter number or phone number
    decimal Amount);                // exact decimal, never float

public interface IBillerAdapter
{
    string BillerCode { get; }
    Task<BillerResult> PayAsync(BillerPaymentRequest request, CancellationToken ct = default);
    Task<BillerResult> CheckStatusAsync(string paymentReference, CancellationToken ct = default);
}

// Part A implements this: called when a biller gives a FINAL answer later
// (callback or retry). Part C never changes payment state itself.
public interface IBillerOutcomeSink
{
    Task OnFinalResultAsync(string paymentReference, BillerResult result, CancellationToken ct = default);
}

// Part A implements this: lets the callback endpoint reject unknown references (A-08).
public interface IPaymentLookup
{
    Task<bool> ExistsAsync(string paymentReference, CancellationToken ct = default);
}
