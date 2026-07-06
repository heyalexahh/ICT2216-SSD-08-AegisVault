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
<<<<<<< HEAD
    private readonly iAuditHashingService hashing;
    private readonly iAuditSigningService signing;
    private readonly AuditCanonicalizer canonicalizer;
    private readonly AdminAlertControl? adminAlert;
=======
    private readonly IAuditHashingService hashing;
    private readonly IAuditSigningService signing;
    private readonly AuditCanonicalizer canonicalizer;
>>>>>>> origin/dev

    public AuditVerificationControl(
        AuditDbContext db,
        AuditLogControl auditLogControl,
<<<<<<< HEAD
        iAuditHashingService hashing,
        iAuditSigningService signing,
        AuditCanonicalizer canonicalizer,
        AdminAlertControl? adminAlert = null)
=======
        IAuditHashingService hashing,
        IAuditSigningService signing,
        AuditCanonicalizer canonicalizer)
>>>>>>> origin/dev
    {
        this.db = db;
        this.auditLogControl = auditLogControl;
        this.hashing = hashing;
        this.signing = signing;
        this.canonicalizer = canonicalizer;
<<<<<<< HEAD
        this.adminAlert = adminAlert;
=======
>>>>>>> origin/dev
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
        var precedingLog = range.First is null
            ? null
            : await db.AuditLogs.AsNoTracking().Where(log => log.SequenceNo < range.First).OrderByDescending(log => log.SequenceNo).FirstOrDefaultAsync(cancellationToken);
        var firstAvailableSequence = await db.AuditLogs.AsNoTracking().MinAsync(log => (long?)log.SequenceNo, cancellationToken);
        var anchorCoveredLogs = anchors.Count == 0
            ? new List<AuditLog>()
            : await db.AuditLogs.AsNoTracking()
                .Where(log => log.SequenceNo >= anchors.Min(anchor => anchor.FirstSequenceNo) && log.SequenceNo <= anchors.Max(anchor => anchor.LastSequenceNo))
                .OrderBy(log => log.SequenceNo)
                .ToListAsync(cancellationToken);
        var previousAnchors = anchors.Count == 0
            ? new List<AuditAnchor>()
            : await db.AuditAnchors.AsNoTracking()
                .Where(anchor => anchor.AnchorHeight < anchors.Min(item => item.AnchorHeight))
                .OrderByDescending(anchor => anchor.AnchorHeight)
                .Take(1)
                .ToListAsync(cancellationToken);

        var result = VerifyLogs(logs, anchors, range.First, range.Last, precedingLog, firstAvailableSequence, anchorCoveredLogs, previousAnchors.FirstOrDefault());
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

<<<<<<< HEAD
        // FSR-6.6: a failed integrity check alerts administrators
        if (result.Result != AuditVerificationResult.VALID && adminAlert is not null)
        {
            await adminAlert.RaiseAsync(
                Entities.App.NotificationEventType.SECURITY_ALERT,
                "Audit chain integrity failure",
                $"Audit chain verification returned {result.Result}" +
                (result.FailedSequenceNo is not null ? $" at sequence {result.FailedSequenceNo}." : "."),
                cancellationToken);
        }

=======
>>>>>>> origin/dev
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

    private VerificationOutcome VerifyLogs(
        IReadOnlyList<AuditLog> logs,
        IReadOnlyList<AuditAnchor> anchors,
        long? first,
        long? last,
        AuditLog? precedingLog,
        long? firstAvailableSequence,
        IReadOnlyList<AuditLog> anchorCoveredLogs,
        AuditAnchor? previousAnchor)
    {
        if (first is null || last is null || logs.Count == 0) return new(AuditVerificationResult.INCOMPLETE_RANGE, null, "No audit entries available for selected scope.");
        if (first > last) return new(AuditVerificationResult.INCOMPLETE_RANGE, first, "Selected sequence range is invalid.");
        var expectedCount = last.Value - first.Value + 1;
        if (logs.Count != expectedCount)
        {
            var present = logs.Select(log => log.SequenceNo).ToHashSet();
            for (var sequence = first.Value; sequence <= last.Value; sequence++)
            {
                if (!present.Contains(sequence)) return new(AuditVerificationResult.MISSING_SEQUENCE, sequence, "Sequence range has missing audit rows.");
            }

            return new(AuditVerificationResult.MISSING_SEQUENCE, first, "Sequence range has duplicate or missing audit rows.");
        }

        if (precedingLog is null)
        {
            if (firstAvailableSequence is not null && logs[0].SequenceNo != firstAvailableSequence.Value)
            {
                return new(AuditVerificationResult.MISSING_SEQUENCE, logs[0].SequenceNo - 1, "Unable to verify range boundary because the preceding audit row is missing.");
            }

            if (!string.IsNullOrWhiteSpace(logs[0].PreviousHash))
            {
                return new(AuditVerificationResult.BROKEN_PREVIOUS_HASH, logs[0].SequenceNo, "First audit row has an unexpected previous hash.");
            }
        }
        else if (!string.Equals(logs[0].PreviousHash, precedingLog.EntryHash, StringComparison.OrdinalIgnoreCase))
        {
            return new(AuditVerificationResult.BROKEN_PREVIOUS_HASH, logs[0].SequenceNo, "First in-scope previous hash does not match the preceding audit row.");
        }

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
            var covered = anchorCoveredLogs
                .Where(log => log.SequenceNo >= anchor.FirstSequenceNo && log.SequenceNo <= anchor.LastSequenceNo)
                .OrderBy(log => log.SequenceNo)
                .ToList();
            var expectedAnchorCount = anchor.LastSequenceNo - anchor.FirstSequenceNo + 1;
            if (covered.Count != expectedAnchorCount) return new(AuditVerificationResult.INVALID_ANCHOR, anchor.FirstSequenceNo, "Anchor range is missing covered audit rows.");

            var tip = covered.LastOrDefault();
            if (tip is null || !string.Equals(anchor.AuditTipHash, tip.EntryHash, StringComparison.OrdinalIgnoreCase)) return new(AuditVerificationResult.INVALID_ANCHOR, anchor.LastSequenceNo, "Anchor tip hash does not match the last covered audit log.");
            if (covered.Any(log => log.AnchorId != anchor.AnchorId)) return new(AuditVerificationResult.INVALID_ANCHOR, anchor.FirstSequenceNo, "Covered audit rows do not point back to the expected anchor.");

            var recomputedRoot = hashing.Sha256Hex(string.Join('|', covered.Select(log => log.EntryHash)));
            if (!string.Equals(anchor.AnchorRootHash, recomputedRoot, StringComparison.OrdinalIgnoreCase)) return new(AuditVerificationResult.INVALID_ANCHOR, anchor.FirstSequenceNo, "Anchor root hash does not match covered audit rows.");

            if (previousAnchor is not null && anchor.AnchorHeight == previousAnchor.AnchorHeight + 1 && !string.Equals(anchor.PrevAnchorHash, previousAnchor.AnchorHash, StringComparison.OrdinalIgnoreCase))
            {
                return new(AuditVerificationResult.INVALID_ANCHOR, anchor.FirstSequenceNo, "Anchor previous hash does not link to prior anchor.");
            }

            var recomputedAnchorHash = hashing.Sha256Hex(string.Join('|', new[]
            {
                "audit-anchor-v1",
                anchor.AnchorHeight.ToString(),
                anchor.AnchorTime.ToUniversalTime().ToString("O"),
                anchor.FirstSequenceNo.ToString(),
                anchor.LastSequenceNo.ToString(),
                anchor.AuditTipHash,
                anchor.AnchorRootHash,
                anchor.PrevAnchorHash ?? "",
                anchor.PowNonce?.ToString() ?? "",
                anchor.DifficultyBits?.ToString() ?? "",
            }));
            if (!string.Equals(anchor.AnchorHash, recomputedAnchorHash, StringComparison.OrdinalIgnoreCase)) return new(AuditVerificationResult.INVALID_ANCHOR, anchor.FirstSequenceNo, "Anchor hash does not match canonical anchor fields.");
            if (anchor.DifficultyBits is > 0 && !MeetsDifficulty(anchor.AnchorHash, anchor.DifficultyBits.Value)) return new(AuditVerificationResult.INVALID_ANCHOR, anchor.FirstSequenceNo, "Anchor hash does not meet configured proof-of-work difficulty.");

            previousAnchor = anchor;
        }

        return new(AuditVerificationResult.VALID, null, "Audit chain integrity confirmed.");
    }

    private async Task<(long? First, long? Last)> ResolveRangeAsync(AuditVerificationRequest request, CancellationToken cancellationToken)
    {
        var first = await db.AuditLogs.AsNoTracking().MinAsync(log => (long?)log.SequenceNo, cancellationToken);
        var last = await db.AuditLogs.AsNoTracking().MaxAsync(log => (long?)log.SequenceNo, cancellationToken);
        if (request.ScopeType == "CUSTOM_RANGE") return (request.FirstSequenceNo ?? first, request.LastSequenceNo ?? last);
        if (request.ScopeType == "NEW_SINCE_LAST")
        {
            var latestVerification = await db.AuditVerifications.AsNoTracking()
                .Where(verification => verification.VerificationResult == AuditVerificationResult.VALID && verification.LastSequenceNo != null)
                .OrderByDescending(verification => verification.CompletedAt ?? verification.VerificationTime)
                .FirstOrDefaultAsync(cancellationToken);
            var next = latestVerification?.LastSequenceNo + 1;
            return next is null || last is null || next > last ? (null, null) : (next, last);
        }
        if (request.ScopeType == "DATE_RANGE")
        {
            var query = db.AuditLogs.AsNoTracking();
            if (request.From is not null) query = query.Where(log => log.TimestampUtc >= request.From);
            if (request.To is not null) query = query.Where(log => log.TimestampUtc <= request.To);
            return (await query.MinAsync(log => (long?)log.SequenceNo, cancellationToken), await query.MaxAsync(log => (long?)log.SequenceNo, cancellationToken));
        }
        return (first, last);
    }

    private static bool MeetsDifficulty(string hash, int difficultyBits)
    {
        var fullZeroNibbles = difficultyBits / 4;
        var remainingBits = difficultyBits % 4;
        if (hash.Length < fullZeroNibbles) return false;
        for (var i = 0; i < fullZeroNibbles; i++)
        {
            if (hash[i] != '0') return false;
        }

        if (remainingBits == 0) return true;
        if (hash.Length <= fullZeroNibbles) return false;
        var nibble = Convert.ToInt32(hash[fullZeroNibbles].ToString(), 16);
        var mask = 0xF << (4 - remainingBits);
        return (nibble & mask) == 0;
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
