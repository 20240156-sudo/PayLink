namespace PayLink.API.Billers;

public enum RetryOutcome { Resolved, WaitForReconciliation }

// Runs a command at the configured offsets after the payment became Unknown
// (Phase 1 decision: 1, 5 and 15 minutes counted from entering Unknown).
public sealed class UnknownPaymentRetryRunner
{
    private readonly IReadOnlyList<TimeSpan> _offsets;
    private readonly Func<TimeSpan, CancellationToken, Task> _delay;

    public UnknownPaymentRetryRunner(IEnumerable<TimeSpan> offsetsFromUnknown, Func<TimeSpan, CancellationToken, Task>? delay = null)
    {
        _offsets = offsetsFromUnknown.OrderBy(o => o).ToList();
        _delay = delay ?? ((d, ct) => Task.Delay(d, ct));
    }

    public async Task<RetryOutcome> RunAsync(IRetryCommand command, CancellationToken ct = default)
    {
        var elapsed = TimeSpan.Zero;
        foreach (var offset in _offsets)
        {
            await _delay(offset - elapsed, ct);
            elapsed = offset;
            if (await command.ExecuteAsync(ct))
                return RetryOutcome.Resolved;
        }
        return RetryOutcome.WaitForReconciliation;
    }
}
