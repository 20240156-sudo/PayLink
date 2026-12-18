
using Microsoft.Extensions.DependencyInjection;
using PayLink.API.PaymentCore.Infrastructure.Persistence;

namespace PayLink.API.Notifications;

public sealed class NotificationDispatcher
{
    private const int MaxAttempts = 4;

    private readonly IEnumerable<INotificationSender> _senders;
    private readonly TimeSpan _retryDelay;
    private readonly ILogger<NotificationDispatcher> _logger;
    private readonly IServiceScopeFactory? _scopeFactory;

    // Preserves compatibility with existing unit tests.
    public NotificationDispatcher(
        IEnumerable<INotificationSender> senders,
        TimeSpan retryDelay,
        ILogger<NotificationDispatcher> logger)
        : this(senders, retryDelay, logger, null)
    {
    }

    public NotificationDispatcher(
        IEnumerable<INotificationSender> senders,
        TimeSpan retryDelay,
        ILogger<NotificationDispatcher> logger,
        IServiceScopeFactory? scopeFactory)
    {
        _senders = senders;
        _retryDelay = retryDelay;
        _logger = logger;
        _scopeFactory = scopeFactory;
    }

    public async Task<IReadOnlyList<DeliveryResult>> DispatchAsync(
        PaymentFinished payment,
        CancellationToken ct = default)
    {
        var message = payment.Outcome == PaymentOutcome.Completed
            ? $"Payment {payment.PaymentReference} completed."
            : $"Payment {payment.PaymentReference} failed. {payment.Reason}".TrimEnd();

        return await Task.WhenAll(
            _senders.Select(sender => SendAsync(sender, payment, message, ct)));
    }

    private async Task<DeliveryResult> SendAsync(
        INotificationSender sender,
        PaymentFinished payment,
        string message,
        CancellationToken ct)
    {
        var existing = await FindDeliveryAsync(
            payment.PaymentReference, sender.Channel, ct);

        if (existing?.Status == nameof(DeliveryStatus.Delivered))
            return new DeliveryResult(sender.Channel, DeliveryStatus.Delivered, existing.Attempts);

        if (existing?.Status == nameof(DeliveryStatus.Undelivered))
            return new DeliveryResult(sender.Channel, DeliveryStatus.Undelivered, existing.Attempts);

        var attempts = existing?.Attempts ?? 0;
        if (attempts >= MaxAttempts)
        {
            var exhausted = new NotificationDeliveryRow
            {
                PaymentReference = payment.PaymentReference,
                Channel = sender.Channel,
                Status = nameof(DeliveryStatus.Undelivered),
                Attempts = MaxAttempts,
                LastError = existing?.LastError ?? "Maximum delivery attempts exhausted.",
                UpdatedAt = DateTime.UtcNow
            };
            await SaveDeliveryAsync(exhausted, ct);
            return new DeliveryResult(sender.Channel, DeliveryStatus.Undelivered, MaxAttempts);
        }

        for (var attempt = attempts + 1; attempt <= MaxAttempts; attempt++)
        {
            ct.ThrowIfCancellationRequested();

            var row = new NotificationDeliveryRow
            {
                PaymentReference = payment.PaymentReference,
                Channel = sender.Channel,
                Status = "Pending",
                Attempts = attempt,
                LastError = null,
                UpdatedAt = DateTime.UtcNow
            };

            await SaveDeliveryAsync(row, ct);

            try
            {
                await sender.SendAsync(payment.CustomerContact, message, ct);

                row.Status = nameof(DeliveryStatus.Delivered);
                row.LastError = null;
                row.UpdatedAt = DateTime.UtcNow;

                await SaveDeliveryAsync(row, ct);

                return new DeliveryResult(
                    sender.Channel, DeliveryStatus.Delivered, attempt);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                _logger.LogWarning(
                    ex,
                    "{Channel} attempt {Attempt} failed for {Reference}",
                    sender.Channel, attempt, payment.PaymentReference);

                row.Status = attempt == MaxAttempts
                    ? nameof(DeliveryStatus.Undelivered)
                    : "Pending";

                row.LastError = ex.Message;
                row.UpdatedAt = DateTime.UtcNow;

                await SaveDeliveryAsync(row, ct);

                if (attempt < MaxAttempts)
                    await Task.Delay(_retryDelay, ct);
            }
        }

        _logger.LogError(
            "{Channel} undelivered for {Reference}",
            sender.Channel, payment.PaymentReference);

        return new DeliveryResult(
            sender.Channel, DeliveryStatus.Undelivered, MaxAttempts);
    }

    private async Task<NotificationDeliveryRow?> FindDeliveryAsync(
        string paymentReference,
        string channel,
        CancellationToken ct)
    {
        if (_scopeFactory is null)
            return null;

        await using var scope = _scopeFactory.CreateAsyncScope();

        var store = scope.ServiceProvider
            .GetService<INotificationDeliveryStore>();

        return store is null
            ? null
            : await store.FindAsync(paymentReference, channel, ct);
    }

    private async Task SaveDeliveryAsync(
        NotificationDeliveryRow delivery,
        CancellationToken ct)
    {
        if (_scopeFactory is null)
            return;

        await using var scope = _scopeFactory.CreateAsyncScope();

        var store = scope.ServiceProvider
            .GetService<INotificationDeliveryStore>();

        if (store is not null)
            await store.SaveAsync(delivery, ct);
    }
}
