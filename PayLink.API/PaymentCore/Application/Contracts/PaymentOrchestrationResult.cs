namespace PayLink.API.PaymentCore.Application.Contracts;

public record PaymentOrchestrationResult(
    bool Succeeded,
    CreatePaymentResponse? Payment,
    PaymentError? Error,
    bool IsReplay = false
);
