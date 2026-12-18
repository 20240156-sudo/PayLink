using System.Security.Cryptography;
using System.Text;

namespace PayLink.API.WalletApi;

/// <summary>Shared API-key guard for administrative endpoints.</summary>
public static class AdminKeyAuthorization
{
    public static IResult? Check(HttpRequest request, IConfiguration configuration)
    {
        var expected = configuration["Admin:ApiKey"];
        if (string.IsNullOrWhiteSpace(expected))
            return Results.Json(new { error = "ADMIN_NOT_CONFIGURED" }, statusCode: StatusCodes.Status403Forbidden);

        var provided = request.Headers["X-Admin-Key"].ToString();
        if (string.IsNullOrEmpty(provided))
            return Results.Json(new { error = "ADMIN_KEY_REQUIRED" }, statusCode: StatusCodes.Status401Unauthorized);

        var same = CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(provided), Encoding.UTF8.GetBytes(expected));

        return same
            ? null
            : Results.Json(new { error = "ADMIN_KEY_INVALID" }, statusCode: StatusCodes.Status403Forbidden);
    }
}
