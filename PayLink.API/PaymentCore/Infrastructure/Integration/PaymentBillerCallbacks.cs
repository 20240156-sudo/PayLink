using System.Text.Json;
using PayLink.API.Billers;
using PayLink.API.Notifications;
using PayLink.API.PaymentCore.Application.Abstractions;
using PayLink.API.PaymentCore.Application.Contracts;
using PayLink.API.PaymentCore.Application.Idempotency;
using PayLink.API.PaymentCore.Domain;

namespace PayLink.API.PaymentCore.Infrastructure.Integration;

public sealed class PaymentLookup(IPaymentRepository payments) : IPaymentLookup
{
    public async Task<bool> ExistsAsync(string paymentReference, CancellationToken ct = default)
    {
        if (!Guid.TryParse(paymentReference, out var id)) return false;
        var payment = await payments.GetByIdAsync(id, ct);
        return payment is not null && payment.BillerSubmitted &&
               string.Equals(payment.BillerCode, "TOPUPNET", StringComparison.OrdinalIgnoreCase);
    }
}

public sealed class PaymentBillerOutcomeSink(
    IPaymentRepository payments,
    IWalletPaymentGateway wallet,
    IPaymentFraudChecker fraud,
    IIdempotencyStore idempotency,
    UnknownPaymentReconciliationQueue reconciliationQueue,
    IPaymentEventPublisher events,
    ILogger<PaymentBillerOutcomeSink> logger) : IBillerOutcomeSink
{
    public async Task OnFinalResultAsync(string paymentReference, BillerResult result, CancellationToken ct = default)
    {
        if (!Guid.TryParse(paymentReference, out var paymentId))
            throw new InvalidOperationException("Biller callback contains an invalid payment reference.");

        var payment = await payments.GetByIdAsync(paymentId, ct)
            ?? throw new InvalidOperationException("Callback references a payment that does not exist.");
        if (payment.Status is PaymentStatus.Completed or PaymentStatus.Refunded)
            return;
        if (payment.Status is not (PaymentStatus.Unknown or PaymentStatus.SentToBiller))
            throw new InvalidOperationException($"Cannot apply a biller callback to payment status {payment.Status}.");

        if (result.Status == BillerResultStatus.Confirmed)
        {
            var settlement = await wallet.SettleFundsAsync(payment.Id, payment.FeeAmount, CancellationToken.None);
            if (!settlement.Succeeded)
            {
                logger.LogError("Payment {PaymentId} was confirmed by its biller but wallet settlement is not confirmed: {Code}", payment.Id, settlement.ErrorCode);
                if (payment.Status == PaymentStatus.SentToBiller) payment.TransitionTo(PaymentStatus.Unknown);
                await payments.UpdateAsync(payment, CancellationToken.None);
                reconciliationQueue.Enqueue(payment.BillerCode, payment.Id.ToString("D"));
                throw new InvalidOperationException("Wallet settlement is not confirmed; keep payment Unknown for retry.");
            }
            payment.TransitionTo(PaymentStatus.Completed);
            await payments.UpdateAsync(payment, CancellationToken.None);
            await UpdateReplayResultAsync(payment, true, null);
            await PublishAsync(payment, PaymentOutcome.Completed, null);
            return;
        }

        if (result.Status == BillerResultStatus.Refused)
        {
            var release = await wallet.ReleaseFundsAsync(payment.Id, CancellationToken.None);
            if (!release.Succeeded)
            {
                logger.LogError("Biller refused payment {PaymentId}, but wallet release is not confirmed: {Code}", payment.Id, release.ErrorCode);
                if (payment.Status == PaymentStatus.SentToBiller) payment.TransitionTo(PaymentStatus.Unknown);
                await payments.UpdateAsync(payment, CancellationToken.None);
                reconciliationQueue.Enqueue(payment.BillerCode, payment.Id.ToString("D"));
                throw new InvalidOperationException("Wallet release is not confirmed; keep payment Unknown for retry."); // callback log is rolled back
            }
            await fraud.ReleaseReservationAsync(payment.IdempotencyKey, CancellationToken.None);
            payment.TransitionTo(PaymentStatus.Failed);
            payment.TransitionTo(PaymentStatus.Refunded);
            await payments.UpdateAsync(payment, CancellationToken.None);
            await UpdateReplayResultAsync(payment, false, result.Reason ?? "Biller refused payment; funds released.");
            await PublishAsync(payment, PaymentOutcome.Failed, result.Reason);
        }
    }

    private Task UpdateReplayResultAsync(Payment payment, bool succeeded, string? reason)
    {
        var response = new PaymentOrchestrationResult(
            succeeded,
            new CreatePaymentResponse(payment.Id, payment.Status, payment.Amount, payment.Currency),
            succeeded ? null : new PaymentError("BILLER_REFUSED", reason ?? "Biller refused payment."));
        return idempotency.UpdateCompletedResponseAsync(payment.IdempotencyKey, payment.Id,
            succeeded ? 200 : 422, JsonSerializer.Serialize(response), CancellationToken.None);
    }

    private Task PublishAsync(Payment payment, PaymentOutcome outcome, string? reason) =>
        events.PublishAsync(new PaymentFinished(payment.Id.ToString("D"), payment.CustomerContact, outcome, reason), CancellationToken.None);
}
