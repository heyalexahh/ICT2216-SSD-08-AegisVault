using AegisVault.Api.Domain.Entities.Audit;

namespace AegisVault.Api.Domain.Interfaces;

public interface iAuditLog
{
    Task<AuditAppendResult> AppendAsync(AuditAppendRequest request, CancellationToken cancellationToken);
}

public sealed record AuditAppendRequest(
    AuditEventType EventType,
    AuditSeverity Severity,
    AuditTargetType? TargetType,
    Guid? TargetId,
    string SummaryCode,
    string? PayloadHash = null);

public sealed record AuditAppendResult(bool Succeeded, Guid? AuditLogId, long? SequenceNo, string? ErrorCode);
