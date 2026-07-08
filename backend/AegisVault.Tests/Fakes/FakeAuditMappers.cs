using AegisVault.Api.Data.Interfaces.Audit;
using AegisVault.Api.Domain.Entities.Audit;

namespace AegisVault.Tests.Fakes;

// in-memory audit log mapper. Store is public so tests can tamper with rows
// and check that chain verification catches it
public class FakeAuditLogMapper : iAuditLogMapper
{
    public List<AuditLog> Store { get; } = new();

    public Task<AuditLog?> GetTipAsync(CancellationToken cancellationToken)
        => Task.FromResult(Store.OrderByDescending(log => log.SequenceNo).FirstOrDefault());

    public Task<AuditLog?> GetByIdAsync(Guid auditLogId, CancellationToken cancellationToken)
        => Task.FromResult(Store.FirstOrDefault(log => log.AuditLogId == auditLogId));

    public Task<IReadOnlyList<AuditLog>> GetRangeAsync(long firstSequenceNo, long lastSequenceNo, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<AuditLog>>(Store
            .Where(log => log.SequenceNo >= firstSequenceNo && log.SequenceNo <= lastSequenceNo)
            .OrderBy(log => log.SequenceNo)
            .ToList());

    public Task<PagedAuditLogResult> QueryAsync(AuditLogQuery query, CancellationToken cancellationToken)
    {
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var filtered = Store.AsEnumerable();
        if (query.EventType is not null) filtered = filtered.Where(log => log.EventType == query.EventType.Value);
        if (query.Severity is not null) filtered = filtered.Where(log => log.Severity == query.Severity.Value);
        var list = filtered.OrderByDescending(log => log.SequenceNo).ToList();
        var items = list.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return Task.FromResult(new PagedAuditLogResult(items, list.Count));
    }

    // mirrors AuditLogMapper.QueryAdminActionsAsync: allowlist + optional target + DB-side paging
    public Task<IReadOnlyList<AuditLog>> QueryAdminActionsAsync(Guid? targetUserId, int page, int pageSize, CancellationToken cancellationToken)
    {
        var boundedPage = Math.Max(1, page);
        var boundedPageSize = Math.Clamp(pageSize, 1, 100);
        var filtered = Store.Where(log => AegisVault.Api.Data.Mappers.Audit.AuditLogMapper.AdminEventTypes.Contains(log.EventType));
        if (targetUserId is not null) filtered = filtered.Where(log => log.TargetId == targetUserId);
        var items = filtered
            .OrderByDescending(log => log.SequenceNo)
            .Skip((boundedPage - 1) * boundedPageSize)
            .Take(boundedPageSize)
            .ToList();
        return Task.FromResult<IReadOnlyList<AuditLog>>(items);
    }

    public Task InsertAsync(AuditLog auditLog, CancellationToken cancellationToken)
    {
        if (Store.Any(log => log.SequenceNo == auditLog.SequenceNo))
        {
            throw new InvalidOperationException("duplicate sequence_no");
        }
        Store.Add(auditLog);
        return Task.CompletedTask;
    }

    public Task<int> AssignAnchorAsync(long firstSequenceNo, long lastSequenceNo, Guid anchorId, CancellationToken cancellationToken)
    {
        var affected = Store.Where(log => log.SequenceNo >= firstSequenceNo && log.SequenceNo <= lastSequenceNo && log.AnchorId == null).ToList();
        foreach (var log in affected) log.AnchorId = anchorId;
        return Task.FromResult(affected.Count);
    }

    public Task<AuditLog> AppendWithLockAsync(Func<AuditLog?, AuditLog> createAuditLog, CancellationToken cancellationToken)
    {
        // real mapper uses a Postgres advisory lock, tests are single-threaded so this is fine
        var tip = Store.OrderByDescending(log => log.SequenceNo).FirstOrDefault();
        var entry = createAuditLog(tip);
        Store.Add(entry);
        return Task.FromResult(entry);
    }
}

public class FakeAuditVerificationMapper : iAuditVerificationMapper
{
    public List<AuditVerification> Store { get; } = new();

    public Task InsertAsync(AuditVerification verification, CancellationToken cancellationToken)
    {
        Store.Add(verification);
        return Task.CompletedTask;
    }

    public Task<AuditVerification?> GetByIdAsync(Guid verificationId, CancellationToken cancellationToken)
        => Task.FromResult(Store.FirstOrDefault(v => v.VerificationId == verificationId));

    public Task UpdateResultAsync(Guid verificationId, AuditVerificationResult result, int checkedLogCount, long? failedSequenceNo, string? reportHash, string? remarks, DateTimeOffset completedAt, CancellationToken cancellationToken)
        => Task.CompletedTask;
}

public class FakeAuditExportMapper : iAuditExportMapper
{
    public List<AuditExport> Store { get; } = new();

    public Task InsertAsync(AuditExport export, CancellationToken cancellationToken)
    {
        Store.Add(export);
        return Task.CompletedTask;
    }

    public Task<AuditExport?> GetByIdAsync(Guid exportId, CancellationToken cancellationToken)
        => Task.FromResult(Store.FirstOrDefault(e => e.ExportId == exportId));

    public Task<IReadOnlyList<AuditExport>> GetForAuditorAsync(Guid auditorId, int page, int pageSize, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<AuditExport>>(Store.Where(e => e.ExportedByAuditorId == auditorId).ToList());

    public Task UpdateStatusAsync(Guid exportId, AuditExportStatus status, string? fileHash, DateTimeOffset? completedAt, DateTimeOffset? expiresAt, string? failureReason, CancellationToken cancellationToken)
        => Task.CompletedTask;
}
