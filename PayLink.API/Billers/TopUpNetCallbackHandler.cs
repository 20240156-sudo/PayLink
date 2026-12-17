using Microsoft.Extensions.Logging;

namespace PayLink.API.Billers;

public enum CallbackOutcome { Processed, IgnoredDuplicate, Conflict, UnknownReference, Invalid }

// Hard case 6: TopUpNet calls the callback twice with "success" -> completes once,
// the second callback is ignored and logged. Also covers A-08 (conflict, unknown reference).
public sealed class TopUpNetCallbackHandler
{
    private readonly IPaymentLookup _lookup;
    private readonly IBillerCallbackLog _log;
    private readonly IBillerOutcomeSink _sink;
    private readonly ILogger<TopUpNetCallbackHandler> _logger;

    public TopUpNetCallbackHandler(
        IPaymentLookup lookup, IBillerCallbackLog log, IBillerOutcomeSink sink, ILogger<TopUpNetCallbackHandler> logger)
    {
        _lookup = lookup;
        _log = log;
        _sink = sink;
        _logger = logger;
    }

    public async Task<CallbackOutcome> HandleAsync(TopUpNetCallback? callback, CancellationToken ct = default)
    {
        if (callback is null || string.IsNullOrWhiteSpace(callback.Reference)
            || (callback.Status != "success" && callback.Status != "failed"))
        {
            _logger.LogWarning("Invalid TopUpNet callback received");
            return CallbackOutcome.Invalid;
        }

        if (!await _lookup.ExistsAsync(callback.Reference, ct))
        {
            _logger.LogWarning("TopUpNet callback for unknown reference {Reference} rejected", callback.Reference);
            return CallbackOutcome.UnknownReference;
        }

        if (!_log.TryRecord(callback.Reference, callback.Status, out var previous))
        {
            if (previous == callback.Status)
            {
                _logger.LogInformation("Duplicate TopUpNet callback ({Status}) for {Reference} ignored", callback.Status, callback.Reference);
                return CallbackOutcome.IgnoredDuplicate;
            }

            _logger.LogError("Conflicting TopUpNet callback for {Reference}: first {Previous}, now {Status}. Flag for support.",
                callback.Reference, previous, callback.Status);
            return CallbackOutcome.Conflict;
        }

        var result = callback.Status == "success"
            ? new BillerResult(BillerResultStatus.Confirmed, BillerReference: callback.TransactionId)
            : new BillerResult(BillerResultStatus.Refused, BillerReference: callback.TransactionId, Reason: "TopUpNet reported the top-up failed.");

        try
        {
            await _sink.OnFinalResultAsync(callback.Reference, result, ct);
            return CallbackOutcome.Processed;
        }
        catch
        {
            // Do not permanently deduplicate a callback whose financial side-effect was not confirmed.
            _log.Remove(callback.Reference, callback.Status);
            throw;
        }
    }
}
