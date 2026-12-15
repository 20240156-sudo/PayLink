namespace PayLink.API.Billers;
// COMMIT 1 (contracts only). Mirrors BillerResultStatus / BillerResult / BillerAdapter
// from the Phase 1 class diagram. BillerPaymentRequest keeps Part C independent of
// Part A's Payment class; agree this shape with Person A.
public enum BillerResultStatus { Confirmed, Accepted, Refused, Timeout }
public sealed record BillerResult(   //optional information
    BillerResultStatus Status,
    string? BillerReference = null,
    string? ErrorCode = null,
    string? Reason = null);

public sealed record BillerPaymentRequest( //information sent to the biller
    string PaymentReference,        // unique reference sent to the biller
    string SubscriberIdentifier,    // e.g. meter number
    decimal Amount);                // exact decimal, never float

public interface IBillerAdapter
{
    Task<BillerResult> PayAsync(BillerPaymentRequest request, CancellationToken ct = default);
}