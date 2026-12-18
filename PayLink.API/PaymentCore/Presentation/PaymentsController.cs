using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PayLink.API.PaymentCore.Application;
using PayLink.API.PaymentCore.Application.Abstractions;
using PayLink.API.PaymentCore.Application.Contracts;
using PayLink.API.PaymentCore.Domain;
using PayLink.API.WalletApi;

namespace PayLink.API.PaymentCore.Presentation;

[ApiController]
[Route("api/payments")]
public class PaymentsController : ControllerBase
{
    private readonly PaymentOrchestrator _orchestrator;
    private readonly IPaymentRepository _repository;
    private readonly IConfiguration _configuration;

    [ActivatorUtilitiesConstructor]
    public PaymentsController(
        PaymentOrchestrator orchestrator,
        IPaymentRepository repository,
        IConfiguration configuration)
    {
        _orchestrator = orchestrator;
        _repository = repository;
        _configuration = configuration;
    }

    public PaymentsController(
        PaymentOrchestrator orchestrator,
        IPaymentRepository repository)
        : this(orchestrator, repository, new ConfigurationBuilder().Build())
    {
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

        if (result.Payment?.Status == PaymentStatus.Unknown ||
            result.Error?.Code == "WALLET_HOLD_UNKNOWN")
            return Accepted(result);

        if (result.Error?.Code is
            "IDEMPOTENCY_CONFLICT" or "PAYMENT_IN_PROGRESS")
            return Conflict(result);

        if (result.Payment?.Status is
            PaymentStatus.Rejected or PaymentStatus.Refunded ||
            result.Error?.Code is "BILLER_REFUSED" or "RELEASE_UNKNOWN")
            return UnprocessableEntity(result);

        return BadRequest(result);
    }

    [HttpGet("{paymentId:guid}")]
    [ProducesResponseType(typeof(CreatePaymentResponse), 200)]
    [ProducesResponseType(typeof(PaymentError), 404)]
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

    /// <summary>
    /// FR-20: Search a payment by external payment reference (PaymentId GUID in N/D format
    /// or BillerReference) and return its details with full chronological status history.
    /// Requires the X-Admin-Key header.
    /// </summary>
    [HttpGet("/api/admin/payments")]
    [EndpointName("AdminSearchPaymentByReference")]
    [EndpointSummary("Search a payment by reference and inspect its full status history (requires X-Admin-Key)")]
    [Tags("Support payments")]
    [ProducesResponseType(typeof(PaymentHistoryResponse), 200)]
    [ProducesResponseType(typeof(PaymentError), 400)]
    [ProducesResponseType(401)]
    [ProducesResponseType(403)]
    [ProducesResponseType(typeof(PaymentError), 404)]
    public async Task<IActionResult> SearchPaymentByReference(
        [FromQuery] string? reference,
        CancellationToken cancellationToken)
    {
        var denied = AdminKeyAuthorization.Check(Request, _configuration);
        if (denied is not null)
        {
            return ToActionResult(denied);
        }

        if (string.IsNullOrWhiteSpace(reference))
        {
            return BadRequest(new PaymentError(
                "MISSING_PAYMENT_REFERENCE",
                "Query parameter 'reference' is required."));
        }

        var trimmed = reference.Trim();
        var payment = await _repository.GetByReferenceAsync(trimmed, cancellationToken);
        if (payment is null)
        {
            return NotFound(new PaymentError(
                "PAYMENT_NOT_FOUND",
                $"No payment was found for reference '{trimmed}'."));
        }

        var history = await _repository.GetHistoryAsync(payment.Id, cancellationToken);

        var response = new PaymentHistoryResponse(
            payment.Id.ToString("N"),
            payment.Id,
            payment.CustomerId,
            payment.ServiceId,
            payment.BillerCode,
            payment.BillerReference,
            payment.Amount,
            payment.FeeAmount,
            payment.TotalAmount,
            payment.Currency,
            payment.Status,
            payment.CreatedAt,
            history);

        return Ok(response);
    }

    private static IActionResult ToActionResult(IResult result)
    {
        if (result is IStatusCodeHttpResult statusResult &&
            result is IValueHttpResult valueResult)
        {
            return new ObjectResult(valueResult.Value)
            {
                StatusCode = statusResult.StatusCode
            };
        }

        return new StatusCodeResult(
            (result as IStatusCodeHttpResult)?.StatusCode ?? StatusCodes.Status403Forbidden);
    }
}
