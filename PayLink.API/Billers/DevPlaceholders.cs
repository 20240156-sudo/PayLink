using Microsoft.Extensions.Logging;

namespace PayLink.API.Billers;

// Development placeholders until Part A registers the real ones.
public sealed class LoggingBillerOutcomeSink : IBillerOutcomeSink
{
    private readonly ILogger<LoggingBillerOutcomeSink> _logger;
    public LoggingBillerOutcomeSink(ILogger<LoggingBillerOutcomeSink> logger) => _logger = logger;

    public Task OnFinalResultAsync(string paymentReference, BillerResult result, CancellationToken ct = default)
    {
        _logger.LogInformation("Biller final result for {Reference}: {Status}", paymentReference, result.Status);
        return Task.CompletedTask;
    }
}

public sealed class AcceptAllPaymentLookup : IPaymentLookup
{
    public Task<bool> ExistsAsync(string paymentReference, CancellationToken ct = default) => Task.FromResult(true);
}
