namespace PayLink.API.PaymentCore.Domain;

internal interface IPaymentState
{
    PaymentStatus Status { get; }

    IPaymentState TransitionTo(PaymentStatus newStatus);
}


internal sealed class InitiatedState : IPaymentState
{
    public PaymentStatus Status => PaymentStatus.Initiated;

    public IPaymentState TransitionTo(PaymentStatus newStatus) =>
        newStatus switch
        {
            PaymentStatus.FundsHeld => new FundsHeldState(),
            PaymentStatus.Rejected => new RejectedState(),
            PaymentStatus.Unknown => new UnknownState(),
            _ => throw new InvalidOperationException(
                $"Transition from {Status} to {newStatus} is not allowed.")
        };
}


internal sealed class FundsHeldState : IPaymentState
{
    public PaymentStatus Status => PaymentStatus.FundsHeld;

    public IPaymentState TransitionTo(PaymentStatus newStatus) =>
        newStatus switch
        {
            PaymentStatus.SentToBiller => new SentToBillerState(),
            _ => throw InvalidTransition(newStatus)
        };

    private InvalidOperationException InvalidTransition(PaymentStatus status) =>
        new($"Transition from {Status} to {status} is not allowed.");
}

internal sealed class SentToBillerState : IPaymentState
{
    public PaymentStatus Status => PaymentStatus.SentToBiller;

    public IPaymentState TransitionTo(PaymentStatus newStatus) =>
        newStatus switch
        {
            PaymentStatus.Completed => new CompletedState(),
            PaymentStatus.Failed => new FailedState(),
            PaymentStatus.Unknown => new UnknownState(),
            _ => throw InvalidTransition(newStatus)
        };

    private InvalidOperationException InvalidTransition(PaymentStatus status) =>
        new($"Transition from {Status} to {status} is not allowed.");
}

internal sealed class UnknownState : IPaymentState
{
    public PaymentStatus Status => PaymentStatus.Unknown;

    public IPaymentState TransitionTo(PaymentStatus newStatus) =>
        newStatus switch
        {
            PaymentStatus.Completed => new CompletedState(),
            PaymentStatus.Failed => new FailedState(),
            PaymentStatus.Refunded => new RefundedState(),
            _ => throw InvalidTransition(newStatus)
        };

    private InvalidOperationException InvalidTransition(PaymentStatus status) =>
        new($"Transition from {Status} to {status} is not allowed.");
}

internal sealed class FailedState : IPaymentState
{
    public PaymentStatus Status => PaymentStatus.Failed;

    public IPaymentState TransitionTo(PaymentStatus newStatus) =>
        newStatus switch
        {
            PaymentStatus.Refunded => new RefundedState(),
            PaymentStatus.Unknown => new UnknownState(),
            _ => throw InvalidTransition(newStatus)
        };

    private InvalidOperationException InvalidTransition(PaymentStatus status) =>
        new($"Transition from {Status} to {status} is not allowed.");
}

internal sealed class CompletedState : IPaymentState
{
    public PaymentStatus Status => PaymentStatus.Completed;

    public IPaymentState TransitionTo(PaymentStatus newStatus) =>
        throw new InvalidOperationException(
            $"Transition from {Status} to {newStatus} is not allowed.");
}

internal sealed class RejectedState : IPaymentState
{
    public PaymentStatus Status => PaymentStatus.Rejected;

    public IPaymentState TransitionTo(PaymentStatus newStatus) =>
        throw new InvalidOperationException(
            $"Transition from {Status} to {newStatus} is not allowed.");
}

internal sealed class RefundedState : IPaymentState
{
    public PaymentStatus Status => PaymentStatus.Refunded;

    public IPaymentState TransitionTo(PaymentStatus newStatus) =>
        throw new InvalidOperationException(
            $"Transition from {Status} to {newStatus} is not allowed.");
}
