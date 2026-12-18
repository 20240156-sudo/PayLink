
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace PayLink.API.PaymentCore.Infrastructure.Persistence;

public sealed class PaymentCoreDbContextFactory
    : IDesignTimeDbContextFactory<PaymentCoreDbContext>
{
    public PaymentCoreDbContext CreateDbContext(string[] args)
    {
        var connectionString =
            Environment.GetEnvironmentVariable("ConnectionStrings__Default")
            ?? "Host=localhost;Port=5432;Database=PayLinkDesignTime;Username=design_time;Password=design_time";

        var options = new DbContextOptionsBuilder<PaymentCoreDbContext>()
            .UseNpgsql(
                connectionString,
                npgsql => npgsql.MigrationsHistoryTable(
                    "__ef_migrations_payment_core"))
            .Options;

        return new PaymentCoreDbContext(options);
    }
}
