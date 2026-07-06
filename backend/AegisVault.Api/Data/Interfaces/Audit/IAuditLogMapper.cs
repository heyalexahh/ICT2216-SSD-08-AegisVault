using AegisVault.Api.Domain.Entities.Audit;

namespace AegisVault.Api.Data.Interfaces.Audit;

public interface IAuditLogMapper
{
    Task<AuditLog?> GetTipAsync(CancellationToken cancellationToken);
    Task<AuditLog?> GetByIdAsync(Guid auditLogId, CancellationToken cancellationToken);
    Task<IReadOnlyList<AuditLog>> GetRangeAsync(long firstSequenceNo, long lastSequenceNo, CancellationToken cancellationToken);
    Task<PagedAuditLogResult> QueryAsync(AuditLogQuery query, CancellationToken cancellationToken);
    Task<AuditLog> AppendWithLockAsync(Func<AuditLog?, AuditLog> createAuditLog, CancellationToken cancellationToken);
    Task InsertAsync(AuditLog auditLog, CancellationToken cancellationToken);
}

public sealed record AuditLogQuery(
    DateTimeOffset? From,
    DateTimeOffset? To,
    Guid? ActorId,
    string? ActorRole,
    AuditEventType? EventType,
    AuditSeverity? Severity,
    AuditTargetType? TargetType,
    string? SearchTerm,
    int Page,
    int PageSize);

public sealed record PagedAuditLogResult(IReadOnlyList<AuditLog> Items, int TotalCount);
