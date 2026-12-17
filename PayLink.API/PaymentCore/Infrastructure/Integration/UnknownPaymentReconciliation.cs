using System.Threading.Channels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using PayLink.API.Billers;

namespace PayLink.API.PaymentCore.Infrastructure.Integration;

public sealed record UnknownPaymentWorkItem(string BillerCode, string PaymentReference);

public sealed class UnknownPaymentReconciliationQueue
{
    private readonly Channel<UnknownPaymentWorkItem> _channel = Channel.CreateUnbounded<UnknownPaymentWorkItem>(
        new UnboundedChannelOptions { SingleReader = true, SingleWriter = false });

    public bool Enqueue(string billerCode, string paymentReference) =>
        _channel.Writer.TryWrite(new UnknownPaymentWorkItem(billerCode, paymentReference));

    internal IAsyncEnumerable<UnknownPaymentWorkItem> ReadAllAsync(CancellationToken ct) =>
        _channel.Reader.ReadAllAsync(ct);
}

/// <summary>Requeries biller status only; it never replays a financial Pay request.</summary>
public sealed class UnknownPaymentReconciliationWorker(
    UnknownPaymentReconciliationQueue queue,
    IServiceScopeFactory scopeFactory,
    ILogger<UnknownPaymentReconciliationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Recover unresolved biller outcomes left behind by a previous process lifetime.
        try
        {
            using var startupScope = scopeFactory.CreateScope();
            var payments = startupScope.ServiceProvider.GetRequiredService<PayLink.API.PaymentCore.Application.Abstractions.IPaymentRepository>();
            var unknown = await payments.GetUnknownBillerPaymentsAsync(stoppingToken);
            foreach (var payment in unknown)
                queue.Enqueue(payment.BillerCode, payment.Id.ToString("D"));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not reload unresolved biller payments at startup.");
        }

        await foreach (var item in queue.ReadAllAsync(stoppingToken))
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var factory = scope.ServiceProvider.GetRequiredService<BillerAdapterFactory>();
                var sink = scope.ServiceProvider.GetRequiredService<IBillerOutcomeSink>();
                var runner = scope.ServiceProvider.GetRequiredService<UnknownPaymentRetryRunner>();
                var command = new RequeryBillerCommand(item.BillerCode, item.PaymentReference, factory, sink);
                var outcome = await runner.RunAsync(command, stoppingToken);
                if (outcome == RetryOutcome.WaitForReconciliation)
                    logger.LogWarning("Payment {PaymentReference} remains unknown after configured status checks and requires reconciliation.", item.PaymentReference);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Could not reconcile unknown payment {PaymentReference}; it will be retried.", item.PaymentReference);
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
                    queue.Enqueue(item.BillerCode, item.PaymentReference);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
            }
        }
    }
}
