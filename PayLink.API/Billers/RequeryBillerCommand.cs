namespace PayLink.API.Billers;

public sealed class RequeryBillerCommand : IRetryCommand
{
    private readonly string _billerCode;
    private readonly BillerAdapterFactory _factory;
    private readonly IBillerOutcomeSink _sink;

    public RequeryBillerCommand(string billerCode, string paymentReference, BillerAdapterFactory factory, IBillerOutcomeSink sink)
    {
        _billerCode = billerCode;
        PaymentReference = paymentReference;
        _factory = factory;
        _sink = sink;
    }

    public string PaymentReference { get; }

    public async Task<bool> ExecuteAsync(CancellationToken ct = default)
    {
        var result = await _factory.For(_billerCode).CheckStatusAsync(PaymentReference, ct);
        if (result.Status is BillerResultStatus.Confirmed or BillerResultStatus.Refused)
        {
            await _sink.OnFinalResultAsync(PaymentReference, result, ct);
            return true;
        }
        return false;   // Accepted / Timeout: still unknown, never refund automatically
    }
}
