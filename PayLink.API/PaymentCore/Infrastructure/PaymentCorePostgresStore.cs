using System.Data;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using PayLink.API.PaymentCore.Application.Abstractions;
using PayLink.API.PaymentCore.Application.Idempotency;
using PayLink.API.PaymentCore.Domain;
using PayLink.Wallet.Infrastructure;

namespace PayLink.API.PaymentCore.Infrastructure;

/// <summary>
/// Part A persistence in the same PostgreSQL database used by Part B. The wallet's
/// EF migrations are applied first; this store owns two narrowly-scoped A tables.
/// </summary>
public sealed class PaymentCorePostgresStore(WalletDbContext db) : IPaymentRepository, IIdempotencyStore
{
    public async Task AddAsync(Payment payment, CancellationToken cancellationToken = default)
    {
        const string sql = """
            INSERT INTO payment_core_payment
            (payment_id, amount, currency, created_at, status, customer_id, fee_amount, customer_contact, biller_code, idempotency_key, biller_submitted)
            VALUES (@id, @amount, @currency, @created, @status, @customer, @fee, @contact, @biller, @key, @billerSubmitted)
            """;
        await ExecuteAsync(sql, cancellationToken,
            ("id", payment.Id), ("amount", payment.Amount), ("currency", payment.Currency),
            ("created", payment.CreatedAt), ("status", payment.Status.ToString()),
            ("customer", payment.CustomerId), ("fee", payment.FeeAmount),
            ("contact", payment.CustomerContact), ("biller", payment.BillerCode), ("key", payment.IdempotencyKey), ("billerSubmitted", payment.BillerSubmitted));
    }

    public async Task UpdateAsync(Payment payment, CancellationToken cancellationToken = default)
    {
        const string sql = """
            UPDATE payment_core_payment SET amount=@amount, currency=@currency, created_at=@created,
                status=@status, customer_id=@customer, fee_amount=@fee, customer_contact=@contact,
                biller_code=@biller, idempotency_key=@key, biller_submitted=@billerSubmitted
            WHERE payment_id=@id AND status NOT IN ('Completed','Refunded','Rejected')
            """;
        var affected = await ExecuteAsync(sql, cancellationToken,
            ("id", payment.Id), ("amount", payment.Amount), ("currency", payment.Currency),
            ("created", payment.CreatedAt), ("status", payment.Status.ToString()),
            ("customer", payment.CustomerId), ("fee", payment.FeeAmount),
            ("contact", payment.CustomerContact), ("biller", payment.BillerCode), ("key", payment.IdempotencyKey), ("billerSubmitted", payment.BillerSubmitted));
        if (affected == 0)
        {
            var current = await GetByIdAsync(payment.Id, cancellationToken);
            if (current is null) throw new InvalidOperationException($"Payment {payment.Id} was not found for update.");
            if (current.Status is PaymentStatus.Completed or PaymentStatus.Refunded or PaymentStatus.Rejected)
                throw new PaymentAlreadyFinalizedException(payment.Id, current.Status);
            throw new InvalidOperationException($"Payment {payment.Id} could not be updated from its current state.");
        }
    }

    public async Task<Payment?> GetByIdAsync(Guid paymentId, CancellationToken cancellationToken = default)
    {
        await using var lease = await OpenConnectionAsync(cancellationToken);
        await using var command = lease.Connection.CreateCommand();
        command.CommandText = "SELECT payment_id, amount, currency, created_at, status, customer_id, fee_amount, customer_contact, biller_code, idempotency_key, biller_submitted FROM payment_core_payment WHERE payment_id=@id";
        Add(command, "id", paymentId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken)) return null;
        return Payment.Restore(
            reader.GetGuid(0), reader.GetDecimal(1), reader.GetString(2), reader.GetDateTime(3),
            Enum.Parse<PaymentStatus>(reader.GetString(4)), reader.GetGuid(5), reader.GetDecimal(6),
            reader.GetString(7), reader.GetString(8), reader.GetString(9), reader.GetBoolean(10));
    }


    public async Task<IReadOnlyList<Payment>> GetByBillerAndDayAsync(string billerCode, DateOnly day, CancellationToken cancellationToken = default)
    {
        var start = day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var end = start.AddDays(1);
        await using var lease = await OpenConnectionAsync(cancellationToken);
        await using var command = lease.Connection.CreateCommand();
        command.CommandText = "SELECT payment_id, amount, currency, created_at, status, customer_id, fee_amount, customer_contact, biller_code, idempotency_key, biller_submitted FROM payment_core_payment WHERE upper(biller_code)=upper(@biller) AND created_at >= @start AND created_at < @end ORDER BY created_at";
        Add(command, "biller", billerCode); Add(command, "start", start); Add(command, "end", end);
        var payments = new List<Payment>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
            payments.Add(Payment.Restore(reader.GetGuid(0), reader.GetDecimal(1), reader.GetString(2), reader.GetDateTime(3),
                Enum.Parse<PaymentStatus>(reader.GetString(4)), reader.GetGuid(5), reader.GetDecimal(6), reader.GetString(7), reader.GetString(8), reader.GetString(9), reader.GetBoolean(10)));
        return payments;
    }

    public async Task<IReadOnlyList<Payment>> GetUnknownBillerPaymentsAsync(CancellationToken cancellationToken = default)
    {
        await using var lease = await OpenConnectionAsync(cancellationToken);
        await using var command = lease.Connection.CreateCommand();
        command.CommandText = "SELECT payment_id, amount, currency, created_at, status, customer_id, fee_amount, customer_contact, biller_code, idempotency_key, biller_submitted FROM payment_core_payment WHERE status='Unknown' AND biller_submitted=TRUE ORDER BY created_at";
        var payments = new List<Payment>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
            payments.Add(Payment.Restore(reader.GetGuid(0), reader.GetDecimal(1), reader.GetString(2), reader.GetDateTime(3),
                Enum.Parse<PaymentStatus>(reader.GetString(4)), reader.GetGuid(5), reader.GetDecimal(6), reader.GetString(7), reader.GetString(8), reader.GetString(9), reader.GetBoolean(10)));
        return payments;
    }

    public Task AttachPaymentAsync(string key, Guid paymentId, CancellationToken cancellationToken = default) =>
        ExecuteAsync("UPDATE payment_core_idempotency SET payment_id=@payment WHERE idempotency_key=@key AND is_completed=FALSE", cancellationToken,
            ("payment", paymentId), ("key", key));

    public Task UpdateCompletedResponseAsync(string key, Guid paymentId, int statusCode, string responseBody, CancellationToken cancellationToken = default) =>
        ExecuteAsync("UPDATE payment_core_idempotency SET response_status_code=@status, response_body=CAST(@body AS jsonb), is_completed=TRUE WHERE idempotency_key=@key AND payment_id=@payment", cancellationToken,
            ("status", statusCode), ("body", responseBody), ("key", key), ("payment", paymentId));

    public async Task<IdempotencyClaimResult> TryAcquireAsync(string key, string requestHash, CancellationToken cancellationToken = default)
    {
        await using var lease = await OpenConnectionAsync(cancellationToken);
        await using var insert = lease.Connection.CreateCommand();
        insert.CommandText = "INSERT INTO payment_core_idempotency (idempotency_key, request_hash, payment_id, response_status_code, response_body, is_completed, created_at) VALUES (@key,@hash,NULL,0,'{}'::jsonb,FALSE,now()) ON CONFLICT (idempotency_key) DO NOTHING RETURNING idempotency_key";
        Add(insert, "key", key); Add(insert, "hash", requestHash);
        var inserted = await insert.ExecuteScalarAsync(cancellationToken);
        if (inserted is not null) return new IdempotencyClaimResult(IdempotencyClaimStatus.Acquired);

        await using var select = lease.Connection.CreateCommand();
        select.CommandText = "SELECT request_hash, payment_id, response_status_code, response_body::text, is_completed, created_at FROM payment_core_idempotency WHERE idempotency_key=@key";
        Add(select, "key", key);
        await using var reader = await select.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken)) return new IdempotencyClaimResult(IdempotencyClaimStatus.InProgress);
        var record = new IdempotencyRecord
        {
            Key = key,
            RequestHash = reader.GetString(0),
            PaymentId = reader.IsDBNull(1) ? Guid.Empty : reader.GetGuid(1),
            ResponseStatusCode = reader.GetInt32(2),
            ResponseBody = reader.GetString(3),
            IsCompleted = reader.GetBoolean(4),
            CreatedAt = reader.GetDateTime(5)
        };
        if (!string.Equals(record.RequestHash, requestHash, StringComparison.Ordinal))
            return new IdempotencyClaimResult(IdempotencyClaimStatus.Conflict, record);
        return record.IsCompleted
            ? new IdempotencyClaimResult(IdempotencyClaimStatus.Existing, record)
            : new IdempotencyClaimResult(IdempotencyClaimStatus.InProgress, record);
    }

    public async Task CompleteAsync(string key, IdempotencyRecord record, CancellationToken cancellationToken = default)
    {
        const string sql = "UPDATE payment_core_idempotency SET payment_id=@payment, response_status_code=@status, response_body=CAST(@body AS jsonb), is_completed=TRUE WHERE idempotency_key=@key AND request_hash=@hash AND is_completed=FALSE";
        var affected = await ExecuteAsync(sql, cancellationToken,
            ("payment", record.PaymentId), ("status", record.ResponseStatusCode), ("body", record.ResponseBody),
            ("key", key), ("hash", record.RequestHash));
        if (affected != 1)
        {
            await using var lease = await OpenConnectionAsync(cancellationToken);
            await using var check = lease.Connection.CreateCommand();
            check.CommandText = "SELECT payment_id, is_completed FROM payment_core_idempotency WHERE idempotency_key=@key";
            Add(check, "key", key);
            await using var reader = await check.ExecuteReaderAsync(cancellationToken);
            if (await reader.ReadAsync(cancellationToken) && reader.GetBoolean(1) && !reader.IsDBNull(0) && reader.GetGuid(0) == record.PaymentId)
                return; // A final callback may have completed the same payment first.
            throw new InvalidOperationException("Idempotency key was not acquired or belongs to another payment.");
        }
    }

    public Task AbandonAsync(string key, string requestHash, CancellationToken cancellationToken = default) =>
        ExecuteAsync("DELETE FROM payment_core_idempotency WHERE idempotency_key=@key AND request_hash=@hash AND is_completed=FALSE", cancellationToken,
            ("key", key), ("hash", requestHash));

    private async Task<int> ExecuteAsync(string sql, CancellationToken ct, params (string Name, object? Value)[] values)
    {
        await using var lease = await OpenConnectionAsync(ct);
        await using var command = lease.Connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in values) Add(command, name, value);
        return await command.ExecuteNonQueryAsync(ct);
    }

    private async Task<ConnectionLease> OpenConnectionAsync(CancellationToken ct)
    {
        var connection = db.Database.GetDbConnection();
        var closeAfter = connection.State != ConnectionState.Open;
        if (closeAfter) await connection.OpenAsync(ct);
        return new ConnectionLease(connection, closeAfter);
    }

    private static void Add(DbCommand command, string name, object? value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value ?? DBNull.Value;
        command.Parameters.Add(parameter);
    }

    private sealed class ConnectionLease(DbConnection connection, bool closeAfter) : IAsyncDisposable
    {
        public DbConnection Connection { get; } = connection;
        public async ValueTask DisposeAsync()
        {
            if (closeAfter) await Connection.CloseAsync();
        }
    }
}

public static class PaymentCoreSchema
{
    public static Task EnsureCreatedAsync(WalletDbContext db, CancellationToken cancellationToken = default) =>
        db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE IF NOT EXISTS payment_core_payment (
                payment_id uuid PRIMARY KEY,
                amount numeric(18,2) NOT NULL CHECK (amount > 0),
                currency varchar(3) NOT NULL,
                created_at timestamptz NOT NULL,
                status varchar(20) NOT NULL,
                customer_id uuid NOT NULL,
                fee_amount numeric(18,2) NOT NULL CHECK (fee_amount >= 0),
                customer_contact text NOT NULL DEFAULT '',
                biller_code varchar(30) NOT NULL,
                idempotency_key varchar(128) NOT NULL UNIQUE,
                biller_submitted boolean NOT NULL DEFAULT FALSE
            );
            ALTER TABLE payment_core_payment ADD COLUMN IF NOT EXISTS biller_submitted boolean NOT NULL DEFAULT FALSE;
            CREATE TABLE IF NOT EXISTS payment_core_idempotency (
                idempotency_key varchar(128) PRIMARY KEY,
                request_hash varchar(64) NOT NULL,
                payment_id uuid NULL REFERENCES payment_core_payment(payment_id),
                response_status_code integer NOT NULL DEFAULT 0,
                response_body jsonb NOT NULL DEFAULT '{}'::jsonb,
                is_completed boolean NOT NULL DEFAULT FALSE,
                created_at timestamptz NOT NULL DEFAULT now()
            );
            CREATE INDEX IF NOT EXISTS ix_payment_core_payment_status_created ON payment_core_payment(status, created_at);
            """, cancellationToken);
}

public sealed class PaymentAlreadyFinalizedException(Guid paymentId, PaymentStatus currentStatus)
    : InvalidOperationException($"Payment {paymentId} is already finalized as {currentStatus}.")
{
    public Guid PaymentId { get; } = paymentId;
    public PaymentStatus CurrentStatus { get; } = currentStatus;
}
