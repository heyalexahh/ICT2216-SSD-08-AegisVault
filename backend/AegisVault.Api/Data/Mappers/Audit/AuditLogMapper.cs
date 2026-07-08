using AegisVault.Api.Data.Interfaces.Audit;
using AegisVault.Api.Data.UnitOfWork;
using AegisVault.Api.Domain.Entities.Audit;
using Microsoft.EntityFrameworkCore;

namespace AegisVault.Api.Data.Mappers.Audit;

public class AuditLogMapper : iAuditLogMapper
{
    private const long AuditAppendLockKey = 0x0A_E6_15_00_07;
    private readonly AuditDbContext db;
    private readonly AuditReaderDbContext reader;

    public AuditLogMapper(AuditDbContext db, AuditReaderDbContext reader)
    {
        this.db = db;
        this.reader = reader;
    }

    public Task<AuditLog?> GetTipAsync(CancellationToken cancellationToken)
    {
        return db.AuditLogs
            .AsNoTracking()
            .OrderByDescending(log => log.SequenceNo)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public Task<AuditLog?> GetByIdAsync(Guid auditLogId, CancellationToken cancellationToken)
    {
        return reader.AuditLogs
            .AsNoTracking()
            .FirstOrDefaultAsync(log => log.AuditLogId == auditLogId, cancellationToken);
    }

    public async Task<IReadOnlyList<AuditLog>> GetRangeAsync(long firstSequenceNo, long lastSequenceNo, CancellationToken cancellationToken)
    {
        return await reader.AuditLogs
            .AsNoTracking()
            .Where(log => log.SequenceNo >= firstSequenceNo && log.SequenceNo <= lastSequenceNo)
            .OrderBy(log => log.SequenceNo)
            .ToListAsync(cancellationToken);
    }

    // allowlist for the admin account-history views. Only these leak to admins; nothing else
    // (login failures, user-level events) can surface through this path. Kept in sync with
    // AdminActionAuditFilter.Mapped via a cross-check test.
    public static readonly AuditEventType[] AdminEventTypes =
    [
        AuditEventType.ADMIN_ACCOUNT_DISABLED,
        AuditEventType.ADMIN_ACCOUNT_ENABLED,
        AuditEventType.ADMIN_ACCOUNT_UNLOCKED,
        AuditEventType.ADMIN_PASSWORD_RESET_FORCED,
        AuditEventType.ADMIN_ACTION,
    ];

    public async Task<IReadOnlyList<AuditLog>> QueryAdminActionsAsync(Guid? targetUserId, int page, int pageSize, CancellationToken cancellationToken)
    {
        var boundedPage = Math.Max(1, page);
        var boundedPageSize = Math.Clamp(pageSize, 1, 100);

        var query = reader.AuditLogs
            .AsNoTracking()
            .Where(log => AdminEventTypes.Contains(log.EventType));

        if (targetUserId is not null)
        {
            query = query.Where(log => log.TargetId == targetUserId);
        }

        return await query
            .OrderByDescending(log => log.SequenceNo)
            .Skip((boundedPage - 1) * boundedPageSize)
            .Take(boundedPageSize)
            .ToListAsync(cancellationToken);
    }

    public async Task<PagedAuditLogResult> QueryAsync(AuditLogQuery query, CancellationToken cancellationToken)
    {
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        IQueryable<AuditLog> auditLogs = reader.AuditLogs.AsNoTracking();

        if (query.From is not null)
        {
            auditLogs = auditLogs.Where(log => log.TimestampUtc >= query.From.Value);
        }

        if (query.To is not null)
        {
            auditLogs = auditLogs.Where(log => log.TimestampUtc <= query.To.Value);
        }

        if (query.ActorId is not null)
        {
            auditLogs = auditLogs.Where(log => log.ActorId == query.ActorId.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.ActorRole))
        {
            auditLogs = auditLogs.Where(log => log.ActorRole == query.ActorRole);
        }

        if (query.EventType is not null)
        {
            auditLogs = auditLogs.Where(log => log.EventType == query.EventType.Value);
        }

        if (query.Severity is not null)
        {
            auditLogs = auditLogs.Where(log => log.Severity == query.Severity.Value);
        }

        if (query.TargetType is not null)
        {
            auditLogs = auditLogs.Where(log => log.TargetType == query.TargetType.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.SearchTerm))
        {
            var search = query.SearchTerm.Trim();
            var normalizedSearch = search.TrimStart('#').ToLowerInvariant();
            var filteredLogs = await auditLogs
                .OrderByDescending(log => log.SequenceNo)
                .ToListAsync(cancellationToken);

            filteredLogs = filteredLogs.Where(log => MatchesSearch(log, normalizedSearch)).ToList();
            var filteredTotal = filteredLogs.Count;
            var pagedItems = filteredLogs
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToList();

            return new PagedAuditLogResult(pagedItems, filteredTotal);
        }

        var total = await auditLogs.CountAsync(cancellationToken);
        var items = await auditLogs
            .OrderByDescending(log => log.SequenceNo)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedAuditLogResult(items, total);
    }

    private static bool MatchesSearch(AuditLog log, string search)
    {
        if (string.IsNullOrWhiteSpace(search)) return true;
        var actor = $"usr-0x{log.ActorId.ToString("N")[..4]}";
        var fields = new[]
        {
            log.AuditLogId.ToString(),
            log.SequenceNo.ToString(),
            actor,
            log.ActorId.ToString("N"),
            log.ActorRole ?? "",
            log.EventType.ToString(),
            log.Severity.ToString(),
            log.TargetType?.ToString() ?? "",
            log.TargetId?.ToString("N") ?? "",
            log.EventSummary,
            log.EntryHash,
            log.PreviousHash ?? "",
        };

        return fields.Any(field => field.Contains(search, StringComparison.OrdinalIgnoreCase));
    }

    public async Task InsertAsync(AuditLog auditLog, CancellationToken cancellationToken)
    {
        db.AuditLogs.Add(auditLog);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<int> AssignAnchorAsync(long firstSequenceNo, long lastSequenceNo, Guid anchorId, CancellationToken cancellationToken)
    {
        return await db.AuditLogs
            .Where(log => log.SequenceNo >= firstSequenceNo && log.SequenceNo <= lastSequenceNo && log.AnchorId == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(log => log.AnchorId, anchorId), cancellationToken);
    }

    public async Task<AuditLog> AppendWithLockAsync(Func<AuditLog?, AuditLog> createAuditLog, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlRawAsync(
            "SELECT pg_advisory_xact_lock({0})",
            [AuditAppendLockKey],
            cancellationToken);

        var tip = await db.AuditLogs
            .AsNoTracking()
            .OrderByDescending(log => log.SequenceNo)
            .FirstOrDefaultAsync(cancellationToken);

        var auditLog = createAuditLog(tip);
        db.AuditLogs.Add(auditLog);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return auditLog;
    }
}
