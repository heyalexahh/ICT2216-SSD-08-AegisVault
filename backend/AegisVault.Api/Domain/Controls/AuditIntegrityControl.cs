using System.Text.Json;
using AegisVault.Api.Data.UnitOfWork;
using AegisVault.Api.Domain.Entities.Audit;
using Microsoft.EntityFrameworkCore;

namespace AegisVault.Api.Domain.Controls;

public class AuditIntegrityControl
{
    private static readonly JsonSerializerOptions ReportJsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
    };

    private readonly AuditDbContext db;
    private readonly AuditCanonicalizationService canonicalization;
    private readonly AuditChainVerificationService chainVerification;

    public AuditIntegrityControl(AuditDbContext db, AuditCanonicalizationService canonicalization, AuditChainVerificationService chainVerification)
    {
        this.db = db;
        this.canonicalization = canonicalization;
        this.chainVerification = chainVerification;
    }

    public async Task<AuditIntegritySummaryDto> GetSummaryAsync(CancellationToken cancellationToken)
    {
        var totalEntries = await db.AuditLogs.AsNoTracking().CountAsync(cancellationToken);
        var firstSequence = totalEntries == 0 ? null : await db.AuditLogs.AsNoTracking().MinAsync(log => (long?)log.SequenceNo, cancellationToken);
        var latestSequence = totalEntries == 0 ? null : await db.AuditLogs.AsNoTracking().MaxAsync(log => (long?)log.SequenceNo, cancellationToken);
        var firstTimestamp = totalEntries == 0 ? null : await db.AuditLogs.AsNoTracking().OrderBy(log => log.SequenceNo).Select(log => (DateTimeOffset?)log.TimestampUtc).FirstOrDefaultAsync(cancellationToken);
        var latestTimestamp = totalEntries == 0 ? null : await db.AuditLogs.AsNoTracking().OrderByDescending(log => log.SequenceNo).Select(log => (DateTimeOffset?)log.TimestampUtc).FirstOrDefaultAsync(cancellationToken);
        var latestAnchor = await db.AuditAnchors.AsNoTracking().OrderByDescending(anchor => anchor.AnchorHeight).FirstOrDefaultAsync(cancellationToken);
        var latestVerification = await db.AuditVerifications.AsNoTracking().OrderByDescending(item => item.VerificationTime).FirstOrDefaultAsync(cancellationToken);
        var anchoredEntries = await db.AuditLogs.AsNoTracking().CountAsync(log => log.AnchorId != null, cancellationToken);

        return new AuditIntegritySummaryDto(
            TotalEntries: totalEntries,
            FirstSequence: firstSequence,
            LatestSequence: latestSequence,
            FirstTimestamp: firstTimestamp,
            LatestTimestamp: latestTimestamp,
            AnchoredEntries: anchoredEntries,
            AnchorCount: await db.AuditAnchors.AsNoTracking().CountAsync(cancellationToken),
            LatestAnchor: latestAnchor is null ? null : ToAnchorDto(latestAnchor),
            LastVerification: latestVerification is null ? null : ToVerificationDto(latestVerification),
            ChainStatus: totalEntries == 0 ? "No Data" : latestVerification?.VerificationResult == AuditVerificationResult.VALID ? "Healthy" : "Needs Verification");
    }

    public async Task<AuditVerificationDetailDto> RunVerificationAsync(AuditVerificationRequest request, Guid auditorId, CancellationToken cancellationToken)
    {
        var scope = await ResolveScopeAsync(request, cancellationToken);
        var now = DateTimeOffset.UtcNow;
        var verificationId = Guid.NewGuid();
        var rows = scope.FirstSequenceNo is null || scope.LastSequenceNo is null
            ? []
            : await db.AuditLogs
                .AsNoTracking()
                .Where(log => log.SequenceNo >= scope.FirstSequenceNo && log.SequenceNo <= scope.LastSequenceNo)
                .OrderBy(log => log.SequenceNo)
                .ToListAsync(cancellationToken);
        var anchors = scope.FirstSequenceNo is null || scope.LastSequenceNo is null
            ? []
            : await db.AuditAnchors
                .AsNoTracking()
                .Where(anchor => anchor.LastSequenceNo >= scope.FirstSequenceNo && anchor.FirstSequenceNo <= scope.LastSequenceNo)
                .OrderBy(anchor => anchor.AnchorHeight)
                .ToListAsync(cancellationToken);

        var check = chainVerification.Verify(scope.FirstSequenceNo, scope.LastSequenceNo, scope.Description, rows, anchors);
        var preliminaryReport = BuildReport(verificationId, auditorId, request.ScopeType, scope, rows.Count, check, anchors, now, now, reportHash: null);
        var reportHash = AuditCanonicalizationService.Sha256Hex(JsonSerializer.Serialize(preliminaryReport, ReportJsonOptions));
        var report = preliminaryReport with { ReportHash = reportHash };

        var verification = new AuditVerification
        {
            VerificationId = verificationId,
            StartAuditLogId = rows.FirstOrDefault()?.AuditLogId,
            EndAuditLogId = rows.LastOrDefault()?.AuditLogId,
            FirstSequenceNo = scope.FirstSequenceNo,
            LastSequenceNo = scope.LastSequenceNo,
            VerificationTime = now,
            VerifiedByAuditorId = auditorId,
            VerificationResult = check.Result,
            CheckedLogCount = rows.Count,
            FailedSequenceNo = check.FailedSequenceNo,
            ReportHash = reportHash,
            Remarks = check.Remarks,
            CreatedAt = now,
            CompletedAt = now,
        };

        await InsertVerificationAsync(verification, cancellationToken);

        return ToVerificationDetailDto(verification, request.ScopeType, report);
    }

    public async Task<AuditVerificationDetailDto?> GetVerificationAsync(Guid verificationId, CancellationToken cancellationToken)
    {
        var verification = await db.AuditVerifications.AsNoTracking().FirstOrDefaultAsync(item => item.VerificationId == verificationId, cancellationToken);
        if (verification is null) return null;

        var report = await BuildStoredReportAsync(verification, cancellationToken);
        return ToVerificationDetailDto(verification, "STORED_RESULT", report);
    }

    public async Task<AuditIntegrityReportDto?> GetReportAsync(Guid verificationId, CancellationToken cancellationToken)
    {
        var verification = await db.AuditVerifications.AsNoTracking().FirstOrDefaultAsync(item => item.VerificationId == verificationId, cancellationToken);
        return verification is null ? null : await BuildStoredReportAsync(verification, cancellationToken);
    }

    private async Task<ResolvedVerificationScope> ResolveScopeAsync(AuditVerificationRequest request, CancellationToken cancellationToken)
    {
        var total = await db.AuditLogs.AsNoTracking().CountAsync(cancellationToken);
        if (total == 0) return new ResolvedVerificationScope(null, null, "No audit entries available");

        var first = await db.AuditLogs.AsNoTracking().MinAsync(log => log.SequenceNo, cancellationToken);
        var latest = await db.AuditLogs.AsNoTracking().MaxAsync(log => log.SequenceNo, cancellationToken);
        var scopeType = request.ScopeType.Trim().ToUpperInvariant();

        if (scopeType == "NEW_SINCE_LAST")
        {
            var lastVerified = await db.AuditVerifications
                .AsNoTracking()
                .Where(item => item.VerificationResult == AuditVerificationResult.VALID && item.LastSequenceNo != null)
                .OrderByDescending(item => item.LastSequenceNo)
                .FirstOrDefaultAsync(cancellationToken);
            var start = (lastVerified?.LastSequenceNo ?? 0) + 1;
            return start > latest
                ? new ResolvedVerificationScope(null, null, "No new audit entries since the last valid verification")
                : new ResolvedVerificationScope(start, latest, "New Since Last");
        }

        if (scopeType == "CUSTOM_RANGE")
        {
            return new ResolvedVerificationScope(
                request.FirstSequenceNo ?? first,
                request.LastSequenceNo ?? latest,
                "Custom Range");
        }

        if (scopeType == "DATE_RANGE")
        {
            var query = db.AuditLogs.AsNoTracking();
            if (request.From is not null) query = query.Where(log => log.TimestampUtc >= request.From.Value);
            if (request.To is not null) query = query.Where(log => log.TimestampUtc <= request.To.Value);
            var dateFirst = await query.MinAsync(log => (long?)log.SequenceNo, cancellationToken);
            var dateLast = await query.MaxAsync(log => (long?)log.SequenceNo, cancellationToken);
            return new ResolvedVerificationScope(dateFirst, dateLast, "Date Range");
        }

        return new ResolvedVerificationScope(first, latest, "Entire Chain");
    }

    private VerificationCheckResult VerifyRows(ResolvedVerificationScope scope, IReadOnlyList<AuditLog> rows, IReadOnlyList<AuditAnchor> anchors)
    {
        if (scope.FirstSequenceNo is null || scope.LastSequenceNo is null || rows.Count == 0)
        {
            return new VerificationCheckResult(AuditVerificationResult.INCOMPLETE_RANGE, null, scope.Description);
        }

        var expectedCount = scope.LastSequenceNo.Value - scope.FirstSequenceNo.Value + 1;
        if (rows.Count != expectedCount)
        {
            var missing = FindMissingSequence(scope.FirstSequenceNo.Value, scope.LastSequenceNo.Value, rows);
            return new VerificationCheckResult(AuditVerificationResult.MISSING_SEQUENCE, missing, "Audit sequence range is incomplete.");
        }

        for (var index = 0; index < rows.Count; index++)
        {
            var row = rows[index];
            var expectedSequence = scope.FirstSequenceNo.Value + index;
            if (row.SequenceNo != expectedSequence)
            {
                return new VerificationCheckResult(AuditVerificationResult.MISSING_SEQUENCE, expectedSequence, "Audit sequence order is not contiguous.");
            }

            if (index > 0 && !FixedEquals(row.PreviousHash, rows[index - 1].EntryHash))
            {
                return new VerificationCheckResult(AuditVerificationResult.BROKEN_PREVIOUS_HASH, row.SequenceNo, "Previous hash does not match the previous entry hash.");
            }

            if (!FixedEquals(row.EntryHash, canonicalization.ComputeEntryHash(row)))
            {
                return new VerificationCheckResult(AuditVerificationResult.INVALID_HASH, row.SequenceNo, "Entry hash does not match the canonical audit entry payload.");
            }

            if (!canonicalization.VerifyDevelopmentSignature(row))
            {
                return new VerificationCheckResult(AuditVerificationResult.INVALID_SIGNATURE, row.SequenceNo, "Entry signature could not be validated for the signing key.");
            }
        }

        foreach (var anchor in anchors)
        {
            var anchorCheck = VerifyAnchor(anchor, rows);
            if (anchorCheck is not null) return anchorCheck;
        }

        return new VerificationCheckResult(AuditVerificationResult.VALID, null, "Audit chain integrity confirmed.");
    }

    private VerificationCheckResult? VerifyAnchor(AuditAnchor anchor, IReadOnlyList<AuditLog> rows)
    {
        if (anchor.FirstSequenceNo > anchor.LastSequenceNo)
        {
            return new VerificationCheckResult(AuditVerificationResult.INVALID_ANCHOR, anchor.FirstSequenceNo, "Anchor range is invalid.");
        }

        var coveredRows = rows.Where(row => row.SequenceNo >= anchor.FirstSequenceNo && row.SequenceNo <= anchor.LastSequenceNo).ToList();
        if (coveredRows.Count == 0) return null;
        if (coveredRows.Any(row => row.AnchorId != anchor.AnchorId))
        {
            return new VerificationCheckResult(AuditVerificationResult.INVALID_ANCHOR, coveredRows.First(row => row.AnchorId != anchor.AnchorId).SequenceNo, "Anchored audit row points to an unexpected anchor.");
        }

        if (!FixedEquals(anchor.AuditTipHash, coveredRows.Last().EntryHash))
        {
            return new VerificationCheckResult(AuditVerificationResult.INVALID_ANCHOR, anchor.LastSequenceNo, "Anchor tip hash does not match the final covered audit entry.");
        }

        var root = canonicalization.ComputeAnchorRootHash(coveredRows);
        if (!FixedEquals(anchor.AnchorRootHash, root))
        {
            return new VerificationCheckResult(AuditVerificationResult.INVALID_ANCHOR, anchor.FirstSequenceNo, "Anchor root hash does not match covered audit entries.");
        }

        var expectedAnchorHash = canonicalization.ComputeAnchorHash(anchor);
        return FixedEquals(anchor.AnchorHash, expectedAnchorHash)
            ? null
            : new VerificationCheckResult(AuditVerificationResult.INVALID_ANCHOR, anchor.FirstSequenceNo, "Anchor hash does not match canonical anchor payload.");
    }

    private async Task<AuditIntegrityReportDto> BuildStoredReportAsync(AuditVerification verification, CancellationToken cancellationToken)
    {
        var anchor = verification.FirstSequenceNo is null || verification.LastSequenceNo is null
            ? null
            : await db.AuditAnchors
                .AsNoTracking()
                .Where(item => item.LastSequenceNo >= verification.FirstSequenceNo && item.FirstSequenceNo <= verification.LastSequenceNo)
                .OrderByDescending(item => item.AnchorHeight)
                .FirstOrDefaultAsync(cancellationToken);

        return new AuditIntegrityReportDto(
            VerificationId: verification.VerificationId,
            Reference: FormatVerificationReference(verification),
            AuditorId: verification.VerifiedByAuditorId,
            ScopeType: "STORED_RESULT",
            FirstSequenceNo: verification.FirstSequenceNo,
            LastSequenceNo: verification.LastSequenceNo,
            StartedAt: verification.VerificationTime,
            CompletedAt: verification.CompletedAt,
            CheckedLogCount: verification.CheckedLogCount ?? 0,
            Result: verification.VerificationResult.ToString(),
            FailedSequenceNo: verification.FailedSequenceNo,
            Remarks: verification.Remarks,
            LatestAnchor: anchor is null ? null : ToAnchorDto(anchor),
            ReportHash: verification.ReportHash);
    }

    private async Task InsertVerificationAsync(AuditVerification verification, CancellationToken cancellationToken)
    {
        var result = verification.VerificationResult.ToString();
        await db.Database.ExecuteSqlInterpolatedAsync($@"
            INSERT INTO audit.audit_verification (
                verification_id,
                start_audit_log_id,
                end_audit_log_id,
                first_sequence_no,
                last_sequence_no,
                verification_time,
                verified_by_auditor_id,
                verification_result,
                checked_log_count,
                failed_sequence_no,
                report_hash,
                remarks,
                created_at,
                completed_at
            )
            VALUES (
                {verification.VerificationId},
                {verification.StartAuditLogId},
                {verification.EndAuditLogId},
                {verification.FirstSequenceNo},
                {verification.LastSequenceNo},
                {verification.VerificationTime},
                {verification.VerifiedByAuditorId},
                {result}::audit.verification_result,
                {verification.CheckedLogCount},
                {verification.FailedSequenceNo},
                {verification.ReportHash},
                {verification.Remarks},
                {verification.CreatedAt},
                {verification.CompletedAt}
            )", cancellationToken);
    }

    private static AuditIntegrityReportDto BuildReport(
        Guid verificationId,
        Guid auditorId,
        string scopeType,
        ResolvedVerificationScope scope,
        int checkedLogCount,
        AuditChainVerificationOutcome check,
        IReadOnlyList<AuditAnchor> anchors,
        DateTimeOffset startedAt,
        DateTimeOffset completedAt,
        string? reportHash)
    {
        return new AuditIntegrityReportDto(
            VerificationId: verificationId,
            Reference: $"VER-{startedAt:yyyyMMdd}-{verificationId.ToString()[..8]}",
            AuditorId: auditorId,
            ScopeType: scopeType,
            FirstSequenceNo: scope.FirstSequenceNo,
            LastSequenceNo: scope.LastSequenceNo,
            StartedAt: startedAt,
            CompletedAt: completedAt,
            CheckedLogCount: checkedLogCount,
            Result: check.Result.ToString(),
            FailedSequenceNo: check.FailedSequenceNo,
            Remarks: check.Remarks,
            LatestAnchor: anchors.LastOrDefault() is null ? null : ToAnchorDto(anchors.Last()),
            ReportHash: reportHash);
    }

    private static AuditVerificationDetailDto ToVerificationDetailDto(AuditVerification verification, string scopeType, AuditIntegrityReportDto report)
    {
        return new AuditVerificationDetailDto(
            VerificationId: verification.VerificationId,
            Reference: FormatVerificationReference(verification),
            ScopeType: scopeType,
            FirstSequenceNo: verification.FirstSequenceNo,
            LastSequenceNo: verification.LastSequenceNo,
            StartedAt: verification.VerificationTime,
            CompletedAt: verification.CompletedAt,
            CheckedLogCount: verification.CheckedLogCount ?? 0,
            Result: verification.VerificationResult.ToString(),
            FailedSequenceNo: verification.FailedSequenceNo,
            Remarks: verification.Remarks,
            ReportHash: verification.ReportHash,
            Report: report);
    }

    private static AuditVerificationSummaryDto ToVerificationDto(AuditVerification verification)
    {
        return new AuditVerificationSummaryDto(
            VerificationId: verification.VerificationId,
            Reference: FormatVerificationReference(verification),
            Result: verification.VerificationResult.ToString(),
            FirstSequenceNo: verification.FirstSequenceNo,
            LastSequenceNo: verification.LastSequenceNo,
            CheckedLogCount: verification.CheckedLogCount ?? 0,
            FailedSequenceNo: verification.FailedSequenceNo,
            CompletedAt: verification.CompletedAt ?? verification.VerificationTime,
            Remarks: verification.Remarks);
    }

    private static AuditAnchorSummaryDto ToAnchorDto(AuditAnchor anchor)
    {
        return new AuditAnchorSummaryDto(
            AnchorId: anchor.AnchorId,
            Reference: $"ANC-{anchor.AnchorHeight:D3}",
            AnchorHeight: anchor.AnchorHeight,
            FirstSequenceNo: anchor.FirstSequenceNo,
            LastSequenceNo: anchor.LastSequenceNo,
            AnchorTime: anchor.AnchorTime,
            AnchorHash: anchor.AnchorHash);
    }

    private static string FormatVerificationReference(AuditVerification verification)
    {
        return $"VER-{verification.VerificationTime:yyyyMMdd}-{verification.VerificationId.ToString()[..8]}";
    }

    private static long FindMissingSequence(long first, long last, IReadOnlyList<AuditLog> rows)
    {
        var existing = rows.Select(row => row.SequenceNo).ToHashSet();
        for (var sequence = first; sequence <= last; sequence++)
        {
            if (!existing.Contains(sequence)) return sequence;
        }

        return first;
    }

    private static bool FixedEquals(string? left, string? right)
    {
        if (string.IsNullOrWhiteSpace(left) || string.IsNullOrWhiteSpace(right)) return false;
        var leftBytes = System.Text.Encoding.UTF8.GetBytes(left.Trim().ToLowerInvariant());
        var rightBytes = System.Text.Encoding.UTF8.GetBytes(right.Trim().ToLowerInvariant());
        return leftBytes.Length == rightBytes.Length && System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(leftBytes, rightBytes);
    }
}

public sealed record AuditVerificationRequest(
    string ScopeType,
    long? FirstSequenceNo,
    long? LastSequenceNo,
    DateTimeOffset? From,
    DateTimeOffset? To);

public sealed record AuditIntegritySummaryDto(
    int TotalEntries,
    long? FirstSequence,
    long? LatestSequence,
    DateTimeOffset? FirstTimestamp,
    DateTimeOffset? LatestTimestamp,
    int AnchoredEntries,
    int AnchorCount,
    AuditAnchorSummaryDto? LatestAnchor,
    AuditVerificationSummaryDto? LastVerification,
    string ChainStatus);

public sealed record AuditAnchorSummaryDto(
    Guid AnchorId,
    string Reference,
    long AnchorHeight,
    long FirstSequenceNo,
    long LastSequenceNo,
    DateTimeOffset AnchorTime,
    string AnchorHash);

public sealed record AuditVerificationSummaryDto(
    Guid VerificationId,
    string Reference,
    string Result,
    long? FirstSequenceNo,
    long? LastSequenceNo,
    int CheckedLogCount,
    long? FailedSequenceNo,
    DateTimeOffset CompletedAt,
    string? Remarks);

public sealed record AuditVerificationDetailDto(
    Guid VerificationId,
    string Reference,
    string ScopeType,
    long? FirstSequenceNo,
    long? LastSequenceNo,
    DateTimeOffset StartedAt,
    DateTimeOffset? CompletedAt,
    int CheckedLogCount,
    string Result,
    long? FailedSequenceNo,
    string? Remarks,
    string? ReportHash,
    AuditIntegrityReportDto Report);

public sealed record AuditIntegrityReportDto(
    Guid VerificationId,
    string Reference,
    Guid AuditorId,
    string ScopeType,
    long? FirstSequenceNo,
    long? LastSequenceNo,
    DateTimeOffset StartedAt,
    DateTimeOffset? CompletedAt,
    int CheckedLogCount,
    string Result,
    long? FailedSequenceNo,
    string? Remarks,
    AuditAnchorSummaryDto? LatestAnchor,
    string? ReportHash);

internal sealed record ResolvedVerificationScope(long? FirstSequenceNo, long? LastSequenceNo, string Description);

internal sealed record VerificationCheckResult(AuditVerificationResult Result, long? FailedSequenceNo, string Remarks);
