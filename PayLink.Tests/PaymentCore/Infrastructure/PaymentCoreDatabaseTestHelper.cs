using Microsoft.EntityFrameworkCore;
using PayLink.API.PaymentCore.Infrastructure;

namespace PayLink.Tests.PaymentCore.Infrastructure;

internal static class PaymentCoreTestDb
{
    private static readonly SemaphoreSlim MigrationLock = new(1, 1);
    private static bool _migrated;

    public static string? ConnectionString =>
        Environment.GetEnvironmentVariable("ConnectionStrings__Default");

    public static PaymentDbContext NewContext()
    {
        var options = new DbContextOptionsBuilder<PaymentDbContext>()
            .UseNpgsql(
                ConnectionString,
                npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_payment"))
            .Options;

        return new PaymentDbContext(options);
    }

    public static async Task EnsureMigratedAsync()
    {
        if (_migrated)
            return;

        await MigrationLock.WaitAsync();
        try
        {
            if (_migrated)
                return;

            await using var db = NewContext();
            await db.Database.MigrateAsync();
            _migrated = true;
        }
        finally
        {
            MigrationLock.Release();
        }
    }
}

public sealed class RequiresPaymentDatabaseFactAttribute : FactAttribute
{
    public RequiresPaymentDatabaseFactAttribute()
    {
        if (string.IsNullOrEmpty(PaymentCoreTestDb.ConnectionString))
            Skip = "Set ConnectionStrings__Default to run the PostgreSQL PaymentCore tests.";
    }
}
