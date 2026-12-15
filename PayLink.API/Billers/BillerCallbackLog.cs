using System.Collections.Concurrent;

namespace PayLink.API.Billers;

// Remembers the first final status per payment reference.
public interface IBillerCallbackLog
{
    // true = first time this reference got a final status; false = already seen (previousStatus filled).
    bool TryRecord(string reference, string status, out string? previousStatus);
}

// In memory for now. Real storage = table biller_callback_log (Phase 1 ER); needs Person B's migration.
public sealed class InMemoryBillerCallbackLog : IBillerCallbackLog
{
    private readonly ConcurrentDictionary<string, string> _seen = new();

    public bool TryRecord(string reference, string status, out string? previousStatus)
    {
        if (_seen.TryAdd(reference, status))
        {
            previousStatus = null;
            return true;
        }
        previousStatus = _seen[reference];
        return false;
    }
}
