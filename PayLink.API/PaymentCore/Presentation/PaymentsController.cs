using Microsoft.AspNetCore.Mvc;
using PayLink.API.PaymentCore.Application;
using PayLink.API.PaymentCore.Application.Abstractions;
using PayLink.API.PaymentCore.Application.Contracts;
using PayLink.API.PaymentCore.Domain;

namespace PayLink.API.PaymentCore.Presentation;

[ApiController]
[Route("api/payments")]
public class PaymentsController : ControllerBase
{
    private readonly PaymentOrchestrator _orchestrator;
    private readonly IPaymentRepository _repository;

    public PaymentsController(
        PaymentOrchestrator orchestrator,
        IPaymentRepository repository)
    {
        _orchestrator = orchestrator;
        _repository = repository;
    }

    [HttpPost]
    [ProducesResponseType(typeof(PaymentOrchestrationResult), 200)]
    [ProducesResponseType(typeof(PaymentOrchestrationResult), 202)]
    [ProducesResponseType(typeof(PaymentOrchestrationResult), 400)]
    [ProducesResponseType(typeof(PaymentOrchestrationResult), 409)]
    [ProducesResponseType(typeof(PaymentOrchestrationResult), 422)]
    public async Task<IActionResult> CreatePayment(
        [FromBody] CreatePaymentRequest request,
        [FromHeader(Name = "Idempotency-Key")] string idempotencyKey,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
        {
            return BadRequest(new PaymentError(
                "MISSING_IDEMPOTENCY_KEY",
                "Idempotency-Key header is required."));
        }

        var result = await _orchestrator.CreatePaymentAsync(
            request,
            idempotencyKey,
            cancellationToken);

        if (result.Succeeded)
            return Ok(result);

        if (result.Payment?.Status == PaymentStatus.Unknown)
            return Accepted(result);

        if (result.Error?.Code is
            "IDEMPOTENCY_CONFLICT" or "PAYMENT_IN_PROGRESS")
            return Conflict(result);

        if (result.Payment?.Status is
            PaymentStatus.Rejected or PaymentStatus.Refunded ||
            result.Error?.Code == "BILLER_REFUSED")
            return UnprocessableEntity(result);

        return BadRequest(result);
    }

    [HttpGet("{paymentId:guid}")]
    [ProducesResponseType(typeof(CreatePaymentResponse), 200)]
    [ProducesResponseType(404)]
    public async Task<IActionResult> GetPayment(
        Guid paymentId,
        CancellationToken cancellationToken)
    {
        var payment = await _repository.GetByIdAsync(
            paymentId,
            cancellationToken);

        if (payment is null)
        {
            return NotFound(new PaymentError(
                "PAYMENT_NOT_FOUND",
                "Payment was not found."));
        }

        return Ok(new CreatePaymentResponse(
            payment.Id,
            payment.Status,
            payment.Amount,
            payment.Currency));
    }
}
