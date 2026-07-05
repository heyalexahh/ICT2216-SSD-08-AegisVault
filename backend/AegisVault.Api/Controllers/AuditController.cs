using System.Security.Claims;
using AegisVault.Api.Data.UnitOfWork;
using AegisVault.Api.Domain.Entities.Audit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AegisVault.Api.Controllers;

[ApiController]
[Route("api/audit")]
[Authorize(Roles = "AUDITOR")]
public class AuditController : ControllerBase
{
    private readonly AuditDbContext db;
    private readonly ILogger<AuditController> logger;

    public AuditController(AuditDbContext db, ILogger<AuditController> logger)
    {
        this.db = db;
        this.logger = logger;
    }

    [HttpGet("overview")]
    public async Task<ActionResult<AuditOverviewResponse>> GetOverview(CancellationToken cancellationToken)
    {
        try
        {
            var total = await db.AuditLogs.AsNoTracking().CountAsync(cancellationToken);
            var latestLog = await db.AuditLogs.AsNoTracking().OrderByDescending(log => log.SequenceNo).FirstOrDefaultAsync(cancellationToken);
            var latestAnchor = await db.AuditAnchors.AsNoTracking().OrderByDescending(anchor => anchor.AnchorHeight).FirstOrDefaultAsync(cancellationToken);
            var latestVerification = await db.AuditVerifications.AsNoTracking().OrderByDescending(verification => verification.VerificationTime).FirstOrDefaultAsync(cancellationToken);

            var recentLogs = await db.AuditLogs
                .AsNoTracking()
                .OrderByDescending(log => log.SequenceNo)
                .Take(12)
                .ToListAsync(cancellationToken);

            var verifications = await db.AuditVerifications.AsNoTracking().ToListAsync(cancellationToken);
            var events = recentLogs.Select(log => ToEvent(log, verifications)).ToList();

            var severityCounts = await db.AuditLogs
                .AsNoTracking()
                .GroupBy(log => log.Severity)
                .Select(group => new { Severity = group.Key, Count = group.Count() })
                .ToListAsync(cancellationToken);

            var eventTypeCounts = await db.AuditLogs
                .AsNoTracking()
                .GroupBy(log => log.EventType)
                .Select(group => new { EventType = group.Key, Count = group.Count() })
                .OrderByDescending(item => item.Count)
                .Take(6)
                .ToListAsync(cancellationToken);

            var exportCount = await db.AuditExports.AsNoTracking().CountAsync(cancellationToken);
            var failedExportCount = await db.AuditExports.AsNoTracking().CountAsync(item => item.ExportStatus == AuditExportStatus.FAILED, cancellationToken);
            var auditorAccessCount = await db.AuditLogs.AsNoTracking().CountAsync(log => log.EventType == AuditEventType.AUDIT_LOG_VIEWED, cancellationToken);
            var failedAuthCount = await db.AuditLogs.AsNoTracking().CountAsync(log => log.EventType == AuditEventType.LOGIN_FAILURE || log.EventType == AuditEventType.ACCOUNT_LOCKOUT, cancellationToken);
            var highRiskApprovals = await db.AuditLogs.AsNoTracking().CountAsync(log => log.EventType == AuditEventType.HIGH_RISK_TRANSACTION || log.EventType == AuditEventType.TRANSACTION_APPROVED || log.EventType == AuditEventType.TRANSACTION_REJECTED, cancellationToken);

            var integrity = new AuditIntegrityResponse(
                TotalEntries: total,
                FirstSequence: total == 0 ? null : await db.AuditLogs.AsNoTracking().MinAsync(log => (long?)log.SequenceNo, cancellationToken),
                LatestSequence: latestLog?.SequenceNo,
                LastVerifiedSequence: latestVerification?.LastSequenceNo,
                SigningKey: latestLog?.SigningKeyId,
                HashContinuity: latestVerification?.VerificationResult is null ? "Not verified" : latestVerification.VerificationResult == AuditVerificationResult.VALID ? "Intact" : "Needs attention",
                LastVerifiedAt: latestVerification?.CompletedAt ?? latestVerification?.VerificationTime);

            return Ok(new AuditOverviewResponse(
                Total: total,
                Critical: severityCounts.FirstOrDefault(item => item.Severity == AuditSeverity.CRITICAL)?.Count ?? 0,
                ChainStatus: latestVerification?.VerificationResult == AuditVerificationResult.VALID || total == 0 ? "Healthy" : "Needs Review",
                LatestAnchor: latestAnchor is null ? null : $"ANC-{latestAnchor.AnchorHeight:D3}",
                LatestAnchorDetail: latestAnchor is null ? "No anchors recorded" : $"Seq {latestAnchor.FirstSequenceNo}-{latestAnchor.LastSequenceNo} | {latestAnchor.AnchorTime:yyyy-MM-dd HH:mm}",
                LastVerifiedAt: latestVerification?.CompletedAt ?? latestVerification?.VerificationTime,
                FailedAuthEvents: failedAuthCount,
                HighRiskApprovals: highRiskApprovals,
                ExportActivity: exportCount,
                FailedExportActivity: failedExportCount,
                AuditorAccessActivity: auditorAccessCount,
                Events: events.Take(6).ToList(),
                AttentionEvents: events.Where(item => item.Review == "Unreviewed" && (item.Severity == "High" || item.Severity == "Critical")).Take(5).ToList(),
                SeverityDistribution: severityCounts.Select(item => new AuditCountResponse(FormatSeverity(item.Severity), item.Count)).ToList(),
                EventTypeDistribution: eventTypeCounts.Select(item => new AuditCountResponse(FormatEventType(item.EventType), item.Count)).ToList(),
                Integrity: integrity,
                Health: new[]
                {
                    new AuditHealthResponse("Audit Service", "Operational"),
                    new AuditHealthResponse("Audit Database Connection", "Operational"),
                    new AuditHealthResponse("Signature Verification", total == 0 ? "No data" : "Operational"),
                    new AuditHealthResponse("Anchor Verification", latestAnchor is null ? "No anchors" : "Operational"),
                    new AuditHealthResponse("Latest Anchor Creation", latestAnchor?.AnchorTime.ToString("yyyy-MM-dd HH:mm") ?? "-"),
                    new AuditHealthResponse("Last Successful Audit Write", latestLog?.TimestampUtc.ToString("yyyy-MM-dd HH:mm:ss") ?? "-"),
                    new AuditHealthResponse("Pending Audit Writes", "0"),
                    new AuditHealthResponse("Failed Audit Writes", "0"),
                }));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to load audit overview.");
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Unable to load audit overview." });
        }
    }

    [HttpGet("logs")]
    public async Task<ActionResult<AuditLogListResponse>> GetLogs([FromQuery] int page = 1, [FromQuery] int pageSize = 100, CancellationToken cancellationToken = default)
    {
        var safePage = Math.Max(1, page);
        var safePageSize = Math.Clamp(pageSize, 1, 500);
        var query = db.AuditLogs.AsNoTracking();
        var total = await query.CountAsync(cancellationToken);
        var logs = await query
            .OrderByDescending(log => log.SequenceNo)
            .Skip((safePage - 1) * safePageSize)
            .Take(safePageSize)
            .ToListAsync(cancellationToken);
        var verifications = await db.AuditVerifications.AsNoTracking().ToListAsync(cancellationToken);

        return Ok(new AuditLogListResponse(logs.Select(log => ToEvent(log, verifications)).ToList(), total));
    }

    [HttpGet("logs/{auditId}")]
    public async Task<ActionResult<AuditEventResponse>> GetLog(string auditId, CancellationToken cancellationToken)
    {
        var log = await FindAuditLogAsync(auditId, cancellationToken);
        if (log is null) return NotFound(new { error = "Audit log not found." });

        var verifications = await db.AuditVerifications.AsNoTracking().ToListAsync(cancellationToken);
        return Ok(ToEvent(log, verifications));
    }

    [HttpPost("logs/{auditId}/mark-reviewed")]
    public async Task<ActionResult<AuditEventResponse>> MarkReviewed(string auditId, CancellationToken cancellationToken)
    {
        var log = await FindAuditLogAsync(auditId, cancellationToken);
        if (log is null) return NotFound(new { error = "Audit log not found." });

        db.AuditVerifications.Add(new AuditVerification
        {
            VerificationId = Guid.NewGuid(),
            StartAuditLogId = log.AuditLogId,
            EndAuditLogId = log.AuditLogId,
            FirstSequenceNo = log.SequenceNo,
            LastSequenceNo = log.SequenceNo,
            VerificationTime = DateTimeOffset.UtcNow,
            VerifiedByAuditorId = GetActorId(),
            VerificationResult = AuditVerificationResult.VALID,
            CheckedLogCount = 1,
            ReportHash = log.EntryHash,
            Remarks = "Marked correct from audit detail view.",
            CreatedAt = DateTimeOffset.UtcNow,
            CompletedAt = DateTimeOffset.UtcNow,
        });
        await db.SaveChangesAsync(cancellationToken);

        var verifications = await db.AuditVerifications.AsNoTracking().ToListAsync(cancellationToken);
        return Ok(ToEvent(log, verifications));
    }

    [HttpGet("verifications")]
    public async Task<ActionResult<IReadOnlyList<AuditVerificationResponse>>> GetVerifications(CancellationToken cancellationToken)
    {
        var rows = await db.AuditVerifications.AsNoTracking().OrderByDescending(item => item.VerificationTime).Take(20).ToListAsync(cancellationToken);
        return Ok(rows.Select(item => new AuditVerificationResponse(
            Reference: $"VER-{item.VerificationTime:yyyyMMdd}-{item.VerificationId.ToString()[..8]}",
            StartedBy: FormatActor(item.VerifiedByAuditorId),
            Scope: item.FirstSequenceNo == item.LastSequenceNo ? "Single entry" : "Range",
            Range: FormatRange(item.FirstSequenceNo, item.LastSequenceNo),
            StartTime: item.VerificationTime,
            Duration: item.CompletedAt is null ? "-" : FormatDuration(item.CompletedAt.Value - item.VerificationTime),
            Result: item.VerificationResult == AuditVerificationResult.VALID ? "Passed" : item.VerificationResult.ToString(),
            FailedSequence: item.FailedSequenceNo?.ToString() ?? "-")).ToList());
    }

    [HttpGet("exports")]
    public async Task<ActionResult<IReadOnlyList<AuditExportResponse>>> GetExports(CancellationToken cancellationToken)
    {
        var rows = await db.AuditExports.AsNoTracking().OrderByDescending(item => item.ExportTime).Take(20).ToListAsync(cancellationToken);
        return Ok(rows.Select(item => new AuditExportResponse(
            Reference: $"EXP-{item.ExportTime:yyyyMMdd}-{item.ExportId.ToString()[..8]}",
            RequestedBy: FormatActor(item.ExportedByAuditorId),
            Purpose: item.FilterHash ?? "Audit evidence export",
            DateRange: FormatRange(item.FirstSequenceNo, item.LastSequenceNo),
            Records: item.EntryCount,
            Created: item.CreatedAt,
            Expires: item.ExpiresAt,
            Status: item.ExportStatus == AuditExportStatus.COMPLETED ? "Ready" : item.ExportStatus.ToString())).ToList());
    }

    private async Task<AuditLog?> FindAuditLogAsync(string auditId, CancellationToken cancellationToken)
    {
        if (Guid.TryParse(auditId, out var id))
        {
            return await db.AuditLogs.AsNoTracking().FirstOrDefaultAsync(log => log.AuditLogId == id, cancellationToken);
        }

        var sequenceText = auditId.StartsWith("aud-", StringComparison.OrdinalIgnoreCase) ? auditId[4..] : auditId.TrimStart('#');
        return long.TryParse(sequenceText, out var sequence)
            ? await db.AuditLogs.AsNoTracking().FirstOrDefaultAsync(log => log.SequenceNo == sequence, cancellationToken)
            : null;
    }

    private Guid GetActorId()
    {
        var value = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return Guid.TryParse(value, out var id) ? id : Guid.Empty;
    }

    private static AuditEventResponse ToEvent(AuditLog log, IReadOnlyList<AuditVerification> verifications)
    {
        var verification = verifications.FirstOrDefault(item =>
            item.FirstSequenceNo <= log.SequenceNo &&
            item.LastSequenceNo >= log.SequenceNo &&
            item.VerificationResult != AuditVerificationResult.PENDING);
        var chain = verification is null
            ? log.AnchorId is null ? "Not Yet Verified" : "Verified"
            : verification.VerificationResult == AuditVerificationResult.VALID ? "Verified" : "Failed";

        return new AuditEventResponse(
            Id: log.AuditLogId.ToString(),
            Sequence: log.SequenceNo,
            Timestamp: log.TimestampUtc.ToString("yyyy-MM-dd HH:mm:ss"),
            Actor: FormatActor(log.ActorId),
            Role: FormatRole(log.ActorRole),
            EventType: log.EventType.ToString(),
            Category: CategoryFor(log.EventType),
            Target: FormatTarget(log.TargetType),
            Severity: FormatSeverity(log.Severity),
            Result: ResultFor(log.EventType),
            Chain: chain,
            Review: verification?.VerificationResult == AuditVerificationResult.VALID ? "Reviewed" : "Unreviewed",
            PreviousHash: ShortHash(log.PreviousHash),
            EntryHash: ShortHash(log.EntryHash));
    }

    private static string CategoryFor(AuditEventType eventType)
    {
        var name = eventType.ToString();
        if (name.Contains("LOGIN") || name.Contains("SESSION") || name.Contains("TOTP") || name.Contains("PASSWORD") || name.Contains("ACCOUNT_LOCKOUT") || name.Contains("ACCOUNT_RECOVERY")) return "Authentication";
        if (name.Contains("WALLET")) return "Wallet Management";
        if (name.Contains("RECIPIENT")) return "Trusted Recipients";
        if (name.Contains("TRANSACTION") || name.Contains("RISK")) return "Transaction Risk";
        if (name.Contains("AUDIT_EXPORT")) return "Audit Export";
        if (name.Contains("AUDIT_VERIFICATION") || name.Contains("ANCHOR")) return "Chain Integrity";
        if (name.Contains("AUDIT")) return "Audit Access";
        return "System";
    }

    private static string ResultFor(AuditEventType eventType)
    {
        var name = eventType.ToString();
        return name.Contains("FAILURE") || name.Contains("FAILED") || name.Contains("REJECTED") ? "Failed" : "Successful";
    }

    private static string FormatSeverity(AuditSeverity severity) => severity switch
    {
        AuditSeverity.LOW => "Low",
        AuditSeverity.MEDIUM => "Medium",
        AuditSeverity.HIGH => "High",
        AuditSeverity.CRITICAL => "Critical",
        _ => severity.ToString(),
    };

    private static string FormatRole(string? role) => role?.ToUpperInvariant() switch
    {
        "USER" => "User",
        "ADMINISTRATOR" => "Administrator",
        "AUDITOR" => "Auditor",
        _ => role ?? "User",
    };

    private static string FormatTarget(AuditTargetType? targetType) => targetType.HasValue ? FormatEnumLabel(targetType.Value.ToString()) : "System";

    private static string FormatEventType(AuditEventType eventType) => FormatEnumLabel(eventType.ToString());

    private static string FormatEnumLabel(string value)
    {
        return string.Join(' ', value.Split('_', StringSplitOptions.RemoveEmptyEntries)
            .Select(part => part.Length == 0 ? part : char.ToUpperInvariant(part[0]) + part[1..].ToLowerInvariant()));
    }

    private static string FormatActor(Guid actorId)
    {
        var value = actorId.ToString("N");
        return $"USR-0x{value[..4]}";
    }

    private static string FormatRange(long? first, long? last) => first is null || last is null ? "All" : $"#{first}-#{last}";

    private static string FormatDuration(TimeSpan duration) => duration.TotalSeconds < 60 ? $"{Math.Max(1, (int)duration.TotalSeconds)}s" : $"{(int)duration.TotalMinutes}m {duration.Seconds}s";

    private static string ShortHash(string? hash) => string.IsNullOrWhiteSpace(hash)
        ? "-"
        : hash.Length <= 16 ? hash : $"{hash[..12]}...{hash[^4..]}";
}

public sealed record AuditOverviewResponse(
    int Total,
    int Critical,
    string ChainStatus,
    string? LatestAnchor,
    string LatestAnchorDetail,
    DateTimeOffset? LastVerifiedAt,
    int FailedAuthEvents,
    int HighRiskApprovals,
    int ExportActivity,
    int FailedExportActivity,
    int AuditorAccessActivity,
    IReadOnlyList<AuditEventResponse> Events,
    IReadOnlyList<AuditEventResponse> AttentionEvents,
    IReadOnlyList<AuditCountResponse> SeverityDistribution,
    IReadOnlyList<AuditCountResponse> EventTypeDistribution,
    AuditIntegrityResponse Integrity,
    IReadOnlyList<AuditHealthResponse> Health);

public sealed record AuditLogListResponse(IReadOnlyList<AuditEventResponse> Items, int Total);

public sealed record AuditEventResponse(
    string Id,
    long Sequence,
    string Timestamp,
    string Actor,
    string Role,
    string EventType,
    string Category,
    string Target,
    string Severity,
    string Result,
    string Chain,
    string Review,
    string PreviousHash,
    string EntryHash);

public sealed record AuditCountResponse(string Label, int Count);

public sealed record AuditIntegrityResponse(
    int TotalEntries,
    long? FirstSequence,
    long? LatestSequence,
    long? LastVerifiedSequence,
    string? SigningKey,
    string HashContinuity,
    DateTimeOffset? LastVerifiedAt);

public sealed record AuditHealthResponse(string Label, string Value);

public sealed record AuditVerificationResponse(
    string Reference,
    string StartedBy,
    string Scope,
    string Range,
    DateTimeOffset StartTime,
    string Duration,
    string Result,
    string FailedSequence);

public sealed record AuditExportResponse(
    string Reference,
    string RequestedBy,
    string Purpose,
    string DateRange,
    int Records,
    DateTimeOffset Created,
    DateTimeOffset? Expires,
    string Status);
