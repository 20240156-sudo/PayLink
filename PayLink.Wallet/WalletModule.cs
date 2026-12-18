using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PayLink.Wallet.Application;
using PayLink.Wallet.Application.Fees;
using PayLink.Wallet.Application.Fraud;
using PayLink.Wallet.Contracts;
using PayLink.Wallet.Infrastructure;

namespace PayLink.Wallet;

public static class WalletModule
{
    // One call registers the whole Wallet module (database, services, contracts for A and C)
    public static IServiceCollection AddWalletModule(
        this IServiceCollection services,
        string connectionString,
        FeeOptions fees,
        FraudOptions fraud,
        WalletOptions wallet)
    {
        services.AddDbContext<WalletDbContext>(options =>
        {
            if (string.IsNullOrWhiteSpace(connectionString))
                throw new InvalidOperationException("ConnectionStrings__Default is not set");

            options.UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_wallet"));
        });

        // settings (one instance for the whole app)
        services.AddSingleton(fees);
        services.AddSingleton(fraud);
        services.AddSingleton(wallet);
        services.AddSingleton(FeeEngineFactory.Create(fees));

        // fraud state that must survive between requests
        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<IVelocityTracker, InMemoryVelocityTracker>();
        services.AddSingleton<IDailyLimitStore, InMemoryDailyLimitStore>();

        // database-backed pieces (one per request)
        services.AddScoped<IAccountRepository, EfAccountRepository>();
        services.AddScoped<ICustomerRepository, EfCustomerRepository>();
        services.AddScoped<IWalletRepository, EfWalletRepository>();
        services.AddScoped<IFraudAccountStore, EfFraudAccountStore>();
        services.AddScoped<IAuditLog, EfAuditLog>();
        services.AddScoped<ICustomerLevelStore, EfCustomerLevelStore>();

        // my own services
        services.AddScoped<AuthService>();
        services.AddScoped<RegistrationService>();
        services.AddScoped<WalletService>();
        services.AddScoped<CustomerUpgradeService>();

        // the contracts that A and C call
        services.AddScoped<IBillerCatalog, EfBillerCatalog>();
        services.AddScoped<IPaymentFeeCalculator, PaymentFeeCalculator>();
        services.AddScoped<IPaymentFraudChecker, FraudService>();
        services.AddScoped<IWalletPaymentGateway, EfWalletGateway>();

        return services;
    }
}