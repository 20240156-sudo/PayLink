using System.Net;
using System.Text;
using PayLink.API.Billers;

namespace PayLink.Tests.Billers;

internal sealed class StubHandler : HttpMessageHandler
{
    private readonly Func<HttpRequestMessage, string, Task<HttpResponseMessage>> _respond;
    public List<(HttpRequestMessage Request, string Body)> Calls { get; } = new();

    public StubHandler(Func<HttpRequestMessage, string, Task<HttpResponseMessage>> respond) => _respond = respond;

    public static StubHandler Returning(HttpResponseMessage response) =>
        new((_, _) => Task.FromResult(response));

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
        Calls.Add((request, body));
        return await _respond(request, body);
    }

    public static HttpResponseMessage Json(string json, HttpStatusCode code = HttpStatusCode.OK) =>
        new(code) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    public static HttpResponseMessage Xml(string xml, HttpStatusCode code = HttpStatusCode.OK) =>
        new(code) { Content = new StringContent(xml, Encoding.UTF8, "application/xml") };
}

internal sealed class NeverRespondsHandler : HttpMessageHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        return new HttpResponseMessage();
    }
}

internal sealed class FakeAdapter : IBillerAdapter
{
    private readonly BillerResult _status;
    public FakeAdapter(string code, BillerResult? status = null)
    {
        BillerCode = code;
        _status = status ?? new BillerResult(BillerResultStatus.Confirmed);
    }
    public string BillerCode { get; }
    public Task<BillerResult> PayAsync(BillerPaymentRequest request, CancellationToken ct = default) => Task.FromResult(_status);
    public Task<BillerResult> CheckStatusAsync(string paymentReference, CancellationToken ct = default) => Task.FromResult(_status);
}

internal sealed class RecordingSink : IBillerOutcomeSink
{
    public List<(string Reference, BillerResult Result)> Received { get; } = new();
    public Task OnFinalResultAsync(string paymentReference, BillerResult result, CancellationToken ct = default)
    {
        Received.Add((paymentReference, result));
        return Task.CompletedTask;
    }
}

internal sealed class FixedLookup : IPaymentLookup
{
    private readonly bool _exists;
    public FixedLookup(bool exists) => _exists = exists;
    public Task<bool> ExistsAsync(string paymentReference, CancellationToken ct = default) => Task.FromResult(_exists);
}
