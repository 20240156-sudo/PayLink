using System.Text.Json.Serialization;
using PayLink.Wallet;
using PayLink.Wallet.Application.Fees;
using PayLink.Wallet.Application.Fraud;
using PayLink.Wallet.Infrastructure;

namespace PayLink.API.WalletApi;

public static class WalletApiSetup
{
    // Part B: registers the Wallet module (connection string comes from ConnectionStrings__Default)
    public static IServiceCollection AddWalletApi(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("ConnectionStrings__Default is not set");

        var fees = configuration.GetSection("Fees").Get<FeeOptions>()
            ?? throw new InvalidOperationException("The 'Fees' section is missing in appsettings.json");

        var fraud = configuration.GetSection("Fraud").Get<FraudOptions>() ?? new FraudOptions();
        var wallet = configuration.GetSection("Wallet").Get<WalletOptions>() ?? new WalletOptions();

        // enums are shown as words (TopUp) instead of numbers (0) in JSON answers
        services.ConfigureHttpJsonOptions(options =>
            options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

        return services.AddWalletModule(connectionString, fees, fraud, wallet);
    }
}