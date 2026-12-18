using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PayLink.API.Billers;
using PayLink.API.Notifications;
using PayLink.API.PaymentCore.Application.Abstractions;
using PayLink.API.PaymentCore.Domain;

namespace PayLink.API.PaymentCore.Application;

public sealed class PaymentBillerOutcomeSink : IBillerOutcomeSink
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<PaymentBillerOutcomeSink> _logger;

    public PaymentBillerOutcomeSink(
        IServiceScopeFactory scopeFactory,
        ILogger<PaymentBillerOutcomeSink> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public async Task OnFinalResultAsync(
        string paymentReference,
        BillerResult result,
        CancellationToken ct = default)
    {
        if (!Guid.TryParse(paymentReference, out var paymentId))
        {
            _logger.LogWarning(
                "Ignoring biller outcome for invalid payment reference {Reference}",
                paymentReference);
            return;
        }

        if (result.Status is not (BillerResultStatus.Confirmed or BillerResultStatus.Refused))
            return;

        await using var scope = _scopeFactory.CreateAsyncScope();
        var repository = scope.ServiceProvider
            .GetRequiredService<IPaymentRepository>();
        var wallet = scope.ServiceProvider
            .GetRequiredService<IWalletPaymentGateway>();
        var eventPublisher = scope.ServiceProvider
            .GetService<IPaymentEventPublisher>();

        var payment = await repository.GetByIdAsync(paymentId, ct);

        if (payment is null)
        {
            _logger.LogWarning(
                "Payment {PaymentId} was not found when handling biller outcome {Status}",
                paymentId,
                result.Status);
            return;
        }

        if (payment.Status is
            PaymentStatus.Completed or
            PaymentStatus.Refunded or
            PaymentStatus.Rejected)
        {
            _logger.LogInformation(
                "Payment {PaymentId} is already in terminal status {Status}; ignoring {BillerStatus}",
                paymentId,
                payment.Status,
                result.Status);
            return;
        }

        if (result.Status == BillerResultStatus.Confirmed)
        {
            await HandleConfirmedAsync(
                payment,
                result,
                repository,
                wallet,
                eventPublisher);
            return;
        }

        await HandleRefusedAsync(
            payment,
            result,
            repository,
            wallet,
            eventPublisher);
    }

    private async Task HandleConfirmedAsync(
        Payment payment,
        BillerResult result,
        IPaymentRepository repository,
        IWalletPaymentGateway wallet,
        IPaymentEventPublisher? eventPublisher)
    {
        if (payment.Status is not (PaymentStatus.Unknown or PaymentStatus.SentToBiller))
        {
            _logger.LogWarning(
                "Cannot confirm payment {PaymentId} from status {Status}",
                payment.Id,
                payment.Status);
            return;
        }

        payment.SetBillerReference(result.BillerReference);

        WalletOperationResult settlement;

        try
        {
            settlement = await wallet.SettleFundsAsync(
                payment.Id,
                payment.FeeAmount,
                CancellationToken.None);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Wallet settlement threw for payment {PaymentId}",
                payment.Id);
            await repository.UpdateAsync(payment, CancellationToken.None);
            return;
        }

        if (!settlement.Succeeded)
        {
            _logger.LogError(
                "Wallet settlement failed for payment {PaymentId}: {ErrorCode} {ErrorMessage}",
                payment.Id,
                settlement.ErrorCode,
                settlement.ErrorMessage);
            payment.SetFailureReason(settlement.ErrorMessage);
            await repository.UpdateAsync(payment, CancellationToken.None);
            return;
        }

        payment.TransitionTo(PaymentStatus.Completed);
        await repository.UpdateAsync(payment, CancellationToken.None);

        await PublishNotificationSafelyAsync(
            eventPublisher,
            new PaymentFinished(
                payment.Id.ToString(),
                payment.CustomerContact,
                PaymentOutcome.Completed,
                null));
    }

    private async Task HandleRefusedAsync(
        Payment payment,
        BillerResult result,
        IPaymentRepository repository,
        IWalletPaymentGateway wallet,
        IPaymentEventPublisher? eventPublisher)
    {
        if (payment.Status is not (
            PaymentStatus.Unknown or
            PaymentStatus.SentToBiller or
            PaymentStatus.Failed))
        {
            _logger.LogWarning(
                "Cannot mark payment {PaymentId} refused from status {Status}",
                payment.Id,
                payment.Status);
            return;
        }

        payment.SetBillerReference(result.BillerReference);

        var reason = result.Reason
            ?? result.ErrorCode
            ?? "Biller refused the payment.";

        payment.SetFailureReason(reason);

        if (payment.Status is PaymentStatus.Unknown or PaymentStatus.SentToBiller)
        {
            payment.TransitionTo(PaymentStatus.Failed);
            await repository.UpdateAsync(payment, CancellationToken.None);
        }

        WalletOperationResult release;

        try
        {
            release = await wallet.ReleaseFundsAsync(
                payment.Id,
                reason,
                CancellationToken.None);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Wallet release threw for payment {PaymentId}",
                payment.Id);
            release = new WalletOperationResult(
                false,
                "RELEASE_UNKNOWN",
                "Fund release could not be confirmed.");
        }

        if (release.Succeeded)
        {
            payment.TransitionTo(PaymentStatus.Refunded);
            await repository.UpdateAsync(payment, CancellationToken.None);
        }

        await PublishNotificationSafelyAsync(
            eventPublisher,
            new PaymentFinished(
                payment.Id.ToString(),
                payment.CustomerContact,
                PaymentOutcome.Failed,
                reason));
    }

    private async Task PublishNotificationSafelyAsync(
        IPaymentEventPublisher? eventPublisher,
        PaymentFinished notification)
    {
        if (eventPublisher is null)
            return;

        try
        {
            await eventPublisher.PublishAsync(
                notification,
                CancellationToken.None);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Notification publishing failed for payment {Reference}",
                notification.PaymentReference);
        }
    }
}
