using AegisVault.Api.Domain.Entities.Audit;

namespace AegisVault.Api.Data.Interfaces.Audit;

public interface iAuditLogMapper
{
    Task<AuditLog?> GetTipAsync(CancellationToken cancellationToken);
    Task<AuditLog?> GetByIdAsync(Guid auditLogId, CancellationToken cancellationToken);
    Task<IReadOnlyList<AuditLog>> GetRangeAsync(long firstSequenceNo, long lastSequenceNo, CancellationToken cancellationToken);
    Task<PagedAuditLogResult> QueryAsync(AuditLogQuery query, CancellationToken cancellationToken);
    Task<AuditLog> AppendWithLockAsync(Func<AuditLog?, AuditLog> createAuditLog, CancellationToken cancellationToken);
    Task InsertAsync(AuditLog auditLog, CancellationToken cancellationToken);
    // link covered rows to their anchor (FSR-6.5). Only anchor_id is written; content columns stay immutable.
    Task<int> AssignAnchorAsync(long firstSequenceNo, long lastSequenceNo, Guid anchorId, CancellationToken cancellationToken);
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
