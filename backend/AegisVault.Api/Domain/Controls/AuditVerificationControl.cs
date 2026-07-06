using System.Text.Json;
using AegisVault.Api.Data.UnitOfWork;
using AegisVault.Api.Domain.Entities.Audit;
using AegisVault.Api.Domain.Services;
using Microsoft.EntityFrameworkCore;

namespace AegisVault.Api.Domain.Controls;

public sealed class AuditVerificationControl
{
    private readonly AuditDbContext db;
    private readonly AuditLogControl auditLogControl;
    private readonly IAuditHashingService hashing;
    private readonly IAuditSigningService signing;
    private readonly AuditCanonicalizer canonicalizer;

    public AuditVerificationControl(
        AuditDbContext db,
        AuditLogControl auditLogControl,
        IAuditHashingService hashing,
        IAuditSigningService signing,
        AuditCanonicalizer canonicalizer)
    {
        this.db = db;
        this.auditLogControl = auditLogControl;
        this.hashing = hashing;
        this.signing = signing;
        this.canonicalizer = canonicalizer;
    }

    public async Task<AuditIntegritySummaryDto> GetSummaryAsync(CancellationToken cancellationToken)
    {
        var total = await db.AuditLogs.AsNoTracking().CountAsync(cancellationToken);
        var latestLog = await db.AuditLogs.AsNoTracking().OrderByDescending(log => log.SequenceNo).FirstOrDefaultAsync(cancellationToken);
        var firstLog = await db.AuditLogs.AsNoTracking().OrderBy(log => log.SequenceNo).FirstOrDefaultAsync(cancellationToken);
        var anchorCount = await db.AuditAnchors.AsNoTracking().CountAsync(cancellationToken);
        var lastVerification = await db.AuditVerifications.AsNoTracking().OrderByDescending(item => item.VerificationTime).FirstOrDefaultAsync(cancellationToken);

        return new AuditIntegritySummaryDto(
            total,
            firstLog?.SequenceNo,
            latestLog?.SequenceNo,
            firstLog?.TimestampUtc,
            latestLog?.TimestampUtc,
            await db.AuditLogs.AsNoTracking().CountAsync(log => log.AnchorId != null, cancellationToken),
            anchorCount,
            lastVerification is null ? null : ToRecord(lastVerification),
            total == 0 ? "No Data" : lastVerification?.VerificationResult == AuditVerificationResult.VALID ? "Healthy" : "Needs Review");
    }

    public async Task<IReadOnlyList<AuditVerificationRecordDto>> GetHistoryAsync(CancellationToken cancellationToken)
    {
        var rows = await db.AuditVerifications.AsNoTracking().OrderByDescending(item => item.VerificationTime).Take(50).ToListAsync(cancellationToken);
        return rows.Select(ToHistory).ToList();
    }

    public async Task<AuditVerificationDetailDto?> GetAsync(Guid verificationId, CancellationToken cancellationToken)
    {
        var row = await db.AuditVerifications.AsNoTracking().FirstOrDefaultAsync(item => item.VerificationId == verificationId, cancellationToken);
        return row is null ? null : ToDetail(row);
    }

    public async Task<AuditVerificationDetailDto> RunAsync(AuditVerificationRequest request, Guid auditorId, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var range = await ResolveRangeAsync(request, cancellationToken);
        var logs = range.First is null || range.Last is null
            ? new List<AuditLog>()
            : await db.AuditLogs.AsNoTracking().Where(log => log.SequenceNo >= range.First && log.SequenceNo <= range.Last).OrderBy(log => log.SequenceNo).ToListAsync(cancellationToken);
        var anchors = range.First is null || range.Last is null
            ? new List<AuditAnchor>()
            : await db.AuditAnchors.AsNoTracking().Where(anchor => anchor.LastSequenceNo >= range.First && anchor.FirstSequenceNo <= range.Last).OrderBy(anchor => anchor.AnchorHeight).ToListAsync(cancellationToken);

        var result = VerifyLogs(logs, anchors, range.First, range.Last);
        var report = new
        {
            auditorId,
            request.ScopeType,
            firstSequenceNo = range.First,
            lastSequenceNo = range.Last,
            checkedLogCount = logs.Count,
            result.Result,
            result.FailedSequenceNo,
            result.Remarks,
            completedAt = now,
        };
        var reportHash = hashing.Sha256Hex(JsonSerializer.Serialize(report, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
        var verification = new AuditVerification
        {
            VerificationId = Guid.NewGuid(),
            StartAuditLogId = logs.FirstOrDefault()?.AuditLogId,
            EndAuditLogId = logs.LastOrDefault()?.AuditLogId,
            FirstSequenceNo = range.First,
            LastSequenceNo = range.Last,
            VerificationTime = now,
            VerifiedByAuditorId = auditorId,
            VerificationResult = result.Result,
            CheckedLogCount = logs.Count,
            FailedSequenceNo = result.FailedSequenceNo,
            ReportHash = reportHash,
            Remarks = result.Remarks,
            CreatedAt = now,
            CompletedAt = now,
        };
        db.AuditVerifications.Add(verification);
        await db.SaveChangesAsync(cancellationToken);

        await auditLogControl.AppendAsync(new AuditEventRequest(
            AuditEventType.AUDIT_VERIFICATION_COMPLETED,
            result.Result == AuditVerificationResult.VALID ? AuditSeverity.LOW : AuditSeverity.HIGH,
            $"Audit chain verification completed with result {result.Result}.",
            new AuditActorContext(auditorId, "AUDITOR"),
            new AuditTargetContext(AuditTargetType.AUDIT_CHAIN, null),
            new AuditMetadataContext(null, null, null, new Dictionary<string, string?>
            {
                ["verificationId"] = verification.VerificationId.ToString(),
                ["result"] = result.Result.ToString(),
                ["failedSequenceNo"] = result.FailedSequenceNo?.ToString(),
            })),
            cancellationToken);

        return ToDetail(verification);
    }

    public async Task<object?> GetReportAsync(Guid verificationId, CancellationToken cancellationToken)
    {
        var row = await db.AuditVerifications.AsNoTracking().FirstOrDefaultAsync(item => item.VerificationId == verificationId, cancellationToken);
        if (row is null) return null;
        return new
        {
            verificationId = row.VerificationId,
            reference = Reference(row),
            auditorId = row.VerifiedByAuditorId,
            row.FirstSequenceNo,
            row.LastSequenceNo,
            startedAt = row.VerificationTime,
            completedAt = row.CompletedAt,
            checkedLogCount = row.CheckedLogCount ?? 0,
            result = row.VerificationResult.ToString(),
            failedSequenceNo = row.FailedSequenceNo,
            remarks = row.Remarks,
            reportHash = row.ReportHash,
        };
    }

    private VerificationOutcome VerifyLogs(IReadOnlyList<AuditLog> logs, IReadOnlyList<AuditAnchor> anchors, long? first, long? last)
    {
        if (first is null || last is null || logs.Count == 0) return new(AuditVerificationResult.INCOMPLETE_RANGE, null, "No audit entries available for selected scope.");
        var expectedCount = last.Value - first.Value + 1;
        if (logs.Count != expectedCount) return new(AuditVerificationResult.MISSING_SEQUENCE, first, "Sequence range has missing audit rows.");

        string? previous = logs.First().PreviousHash;
        for (var i = 0; i < logs.Count; i++)
        {
            var log = logs[i];
            if (log.SequenceNo != first.Value + i) return new(AuditVerificationResult.MISSING_SEQUENCE, first.Value + i, "Sequence numbers are not contiguous.");
            if (i > 0 && log.PreviousHash != previous) return new(AuditVerificationResult.BROKEN_PREVIOUS_HASH, log.SequenceNo, "Previous hash does not match prior entry hash.");

            var material = canonicalizer.Entry(log.SequenceNo, log.ActorId, log.ActorRole, log.EventType, log.Severity, log.TargetType, log.TargetId, log.EventSummary, log.PayloadHash, log.SourceIpHash, log.UserAgentHash, log.TimestampUtc, log.PreviousHash);
            var recomputed = hashing.Sha256Hex(material);
            if (!string.Equals(recomputed, log.EntryHash, StringComparison.OrdinalIgnoreCase)) return new(AuditVerificationResult.INVALID_HASH, log.SequenceNo, "Current hash does not match canonical audit entry.");
            if (!signing.Verify(log.EntryHash, log.Ed25519Signature, log.SigningKeyId)) return new(AuditVerificationResult.INVALID_SIGNATURE, log.SequenceNo, "Audit signature is invalid.");
            previous = log.EntryHash;
        }

        foreach (var anchor in anchors)
        {
            if (anchor.FirstSequenceNo > anchor.LastSequenceNo) return new(AuditVerificationResult.INVALID_ANCHOR, anchor.FirstSequenceNo, "Anchor has an invalid sequence range.");
            var tip = logs.Where(log => log.SequenceNo <= anchor.LastSequenceNo).OrderByDescending(log => log.SequenceNo).FirstOrDefault();
            if (tip is not null && !string.Equals(anchor.AuditTipHash, tip.EntryHash, StringComparison.OrdinalIgnoreCase)) return new(AuditVerificationResult.INVALID_ANCHOR, tip.SequenceNo, "Anchor tip hash does not match covered audit log.");
        }

        return new(AuditVerificationResult.VALID, null, "Audit chain integrity confirmed.");
    }

    private async Task<(long? First, long? Last)> ResolveRangeAsync(AuditVerificationRequest request, CancellationToken cancellationToken)
    {
        var first = await db.AuditLogs.AsNoTracking().MinAsync(log => (long?)log.SequenceNo, cancellationToken);
        var last = await db.AuditLogs.AsNoTracking().MaxAsync(log => (long?)log.SequenceNo, cancellationToken);
        if (request.ScopeType == "CUSTOM_RANGE") return (request.FirstSequenceNo ?? first, request.LastSequenceNo ?? last);
        if (request.ScopeType == "DATE_RANGE")
        {
            var query = db.AuditLogs.AsNoTracking();
            if (request.From is not null) query = query.Where(log => log.TimestampUtc >= request.From);
            if (request.To is not null) query = query.Where(log => log.TimestampUtc <= request.To);
            return (await query.MinAsync(log => (long?)log.SequenceNo, cancellationToken), await query.MaxAsync(log => (long?)log.SequenceNo, cancellationToken));
        }
        return (first, last);
    }

    private static AuditVerificationSummaryDto ToRecord(AuditVerification row) => new(row.VerificationId, Reference(row), row.VerificationResult.ToString(), row.FirstSequenceNo, row.LastSequenceNo, row.CheckedLogCount ?? 0, row.FailedSequenceNo, row.CompletedAt, row.Remarks);
    private static AuditVerificationRecordDto ToHistory(AuditVerification row) => new(row.VerificationId, Reference(row), $"AUD-0x{row.VerifiedByAuditorId.ToString("N")[..4]}", row.FirstSequenceNo == row.LastSequenceNo ? "Single entry" : "Range", FormatRange(row.FirstSequenceNo, row.LastSequenceNo), row.VerificationTime, row.CompletedAt is null ? "-" : $"{Math.Max(1, (int)(row.CompletedAt.Value - row.VerificationTime).TotalSeconds)}s", row.VerificationResult == AuditVerificationResult.VALID ? "Passed" : row.VerificationResult.ToString(), row.FailedSequenceNo?.ToString() ?? "-");
    private static AuditVerificationDetailDto ToDetail(AuditVerification row) => new(row.VerificationId, Reference(row), row.FirstSequenceNo, row.LastSequenceNo, row.VerificationTime, row.CompletedAt, row.CheckedLogCount ?? 0, row.VerificationResult.ToString(), row.FailedSequenceNo, row.Remarks, row.ReportHash);
    private static string Reference(AuditVerification row) => $"VER-{row.VerificationTime:yyyyMMdd}-{row.VerificationId.ToString()[..8]}";
    private static string FormatRange(long? first, long? last) => first is null || last is null ? "No data" : $"#{first}-#{last}";

    private sealed record VerificationOutcome(AuditVerificationResult Result, long? FailedSequenceNo, string Remarks);
}

public sealed record AuditVerificationRequest(string ScopeType, long? FirstSequenceNo, long? LastSequenceNo, DateTimeOffset? From, DateTimeOffset? To);
public sealed record AuditIntegritySummaryDto(int TotalEntries, long? FirstSequence, long? LatestSequence, DateTimeOffset? FirstTimestamp, DateTimeOffset? LatestTimestamp, int AnchoredEntries, int AnchorCount, AuditVerificationSummaryDto? LastVerification, string ChainStatus);
public sealed record AuditVerificationSummaryDto(Guid VerificationId, string Reference, string Result, long? FirstSequenceNo, long? LastSequenceNo, int CheckedLogCount, long? FailedSequenceNo, DateTimeOffset? CompletedAt, string? Remarks);
public sealed record AuditVerificationRecordDto(Guid VerificationId, string Reference, string StartedBy, string Scope, string Range, DateTimeOffset StartTime, string Duration, string Result, string FailedSequence);
public sealed record AuditVerificationDetailDto(Guid VerificationId, string Reference, long? FirstSequenceNo, long? LastSequenceNo, DateTimeOffset StartedAt, DateTimeOffset? CompletedAt, int CheckedLogCount, string Result, long? FailedSequenceNo, string? Remarks, string? ReportHash);
