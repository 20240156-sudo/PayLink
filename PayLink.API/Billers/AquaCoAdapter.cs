using System.Globalization;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace PayLink.API.Billers;

// AquaCo: SOAP-style XML over HTTP. PLACEHOLDER CONTRACT (team mock, assumption A-09):
// element names and error codes below must be replaced with the instructors' ones.
public sealed class AquaCoAdapter : IBillerAdapter
{
    // Clear reasons for the customer SMS (hard case 3).
    private static readonly Dictionary<string, string> Reasons = new()
    {
        ["AQ-101"] = "The payment amount is higher than the water bill amount.",
        ["AQ-102"] = "The subscriber number was not found."
    };

    private readonly HttpClient _http;
    private readonly TimeSpan _timeout;

    public AquaCoAdapter(HttpClient http, TimeSpan timeout)
    {
        _http = http;
        _timeout = timeout;
    }

    public string BillerCode => "AQUACO";

    public Task<BillerResult> PayAsync(BillerPaymentRequest request, CancellationToken ct = default) =>
        BillerCall.RunAsync(_timeout, ct, async token =>
        {
            var xml = new XDocument(new XElement("PayRequest",
                new XElement("SubscriberNo", request.SubscriberIdentifier),
                new XElement("Amount", request.Amount.ToString("0.00", CultureInfo.InvariantCulture)),
                new XElement("Ref", request.PaymentReference)));
            using var content = new StringContent(xml.ToString(SaveOptions.DisableFormatting), Encoding.UTF8, "application/xml");
            using var response = await _http.PostAsync("soap/pay", content, token);
            return await ReadAsync(response, token);
        });

    public Task<BillerResult> CheckStatusAsync(string paymentReference, CancellationToken ct = default) =>
        BillerCall.RunAsync(_timeout, ct, async token =>
        {
            using var response = await _http.GetAsync($"soap/status/{Uri.EscapeDataString(paymentReference)}", token);
            return await ReadAsync(response, token);
        });

    private static async Task<BillerResult> ReadAsync(HttpResponseMessage response, CancellationToken token)
    {
        if (!response.IsSuccessStatusCode)
            return new BillerResult(BillerResultStatus.Timeout, Reason: $"Biller returned HTTP {(int)response.StatusCode}");

        XElement? root;
        try
        {
            root = XDocument.Parse(await response.Content.ReadAsStringAsync(token)).Root;
        }
        catch (XmlException)
        {
            return new BillerResult(BillerResultStatus.Timeout, Reason: "Unreadable biller response");
        }

        var code = root?.Element("Code")?.Value;
        return root?.Element("Result")?.Value switch
        {
            "OK" => new BillerResult(BillerResultStatus.Confirmed, BillerReference: root.Element("TxnId")?.Value),
            "ERR" => new BillerResult(BillerResultStatus.Refused, ErrorCode: code, Reason: Describe(code)),
            _ => new BillerResult(BillerResultStatus.Timeout, Reason: "Unrecognised biller response")
        };
    }

    private static string Describe(string? code) =>
        code is not null && Reasons.TryGetValue(code, out var reason) ? reason : "AquaCo refused the payment.";
}
