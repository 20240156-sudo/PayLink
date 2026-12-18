using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using PayLink.API.WalletApi;

namespace PayLink.Tests.WalletApi;

public class AdminKeyAuthorizationTests
{
    [Fact]
    public void Check_RejectsRequestsWhenAdminKeyIsNotConfigured()
    {
        var request = new DefaultHttpContext().Request;
        var configuration = new ConfigurationBuilder().Build();

        var result = AdminKeyAuthorization.Check(request, configuration);

        Assert.NotNull(result);
    }

    [Fact]
    public void Check_RejectsRequestsWithoutHeader()
    {
        var request = new DefaultHttpContext().Request;
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Admin:ApiKey"] = "test-admin-key"
            })
            .Build();

        var result = AdminKeyAuthorization.Check(request, configuration);

        Assert.NotNull(result);
    }

    [Fact]
    public void Check_AllowsMatchingAdminKey()
    {
        var request = new DefaultHttpContext().Request;
        request.Headers["X-Admin-Key"] = "test-admin-key";
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Admin:ApiKey"] = "test-admin-key"
            })
            .Build();

        var result = AdminKeyAuthorization.Check(request, configuration);

        Assert.Null(result);
    }

    [Fact]
    public void Check_RejectsIncorrectAdminKey()
    {
        var request = new DefaultHttpContext().Request;
        request.Headers["X-Admin-Key"] = "wrong-key";
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Admin:ApiKey"] = "test-admin-key"
            })
            .Build();

        var result = AdminKeyAuthorization.Check(request, configuration);

        Assert.NotNull(result);
    }
}
