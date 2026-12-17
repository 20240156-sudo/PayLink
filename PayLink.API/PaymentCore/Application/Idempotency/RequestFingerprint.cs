using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace PayLink.API.PaymentCore.Application.Idempotency;

public static class RequestFingerprint
{
    public static string Create(object request)
    {
        ArgumentNullException.ThrowIfNull(request);

        string serializedRequest = JsonSerializer.Serialize(request);

        byte[] requestBytes = Encoding.UTF8.GetBytes(serializedRequest);

        byte[] hashBytes = SHA256.HashData(requestBytes);

        return Convert.ToHexString(hashBytes);
    }
}