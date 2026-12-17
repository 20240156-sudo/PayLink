namespace PayLink.Wallet.Infrastructure;

// Row in table "audit_log". Append-only: there is no update or delete method anywhere.
public class AuditLogEntry
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid? ActorId { get; init; }
    public string Action { get; init; } = "";
    public string EntityType { get; init; } = "";
    public string EntityId { get; init; } = "";
    public string? Details { get; init; }
    public DateTime CreatedAtUtc { get; init; } = DateTime.UtcNow;
}

public interface IAuditLog
{
    void Record(Guid? actorId, string action, string entityType, string entityId, string? details = null);
}

public class EfAuditLog : IAuditLog
{
    private readonly WalletDbContext _db;
    public EfAuditLog(WalletDbContext db) => _db = db;

    public void Record(Guid? actorId, string action, string entityType, string entityId, string? details = null)
    {
        _db.AuditLogs.Add(new AuditLogEntry
        {
            ActorId = actorId,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            Details = details
        });
        _db.SaveChanges();
    }
}