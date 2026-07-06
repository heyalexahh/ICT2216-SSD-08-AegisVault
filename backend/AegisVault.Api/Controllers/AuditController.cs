using System.Security.Claims;
using System.Text;
using System.Text.Json;
using AegisVault.Api.Data.Interfaces.Audit;
using AegisVault.Api.Data.UnitOfWork;
using AegisVault.Api.Domain.Controls;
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
    private readonly iAuditLogMapper auditLogMapper;
    private readonly AuditLogControl auditLogControl;
    private readonly AuditVerificationControl verificationControl;
    private readonly AuditExportControl exportControl;
    private readonly ILogger<AuditController> logger;

    public AuditController(
        AuditDbContext db,
        iAuditLogMapper auditLogMapper,
        AuditLogControl auditLogControl,
        AuditVerificationControl verificationControl,
        AuditExportControl exportControl,
        ILogger<AuditController> logger)
    {
        this.db = db;
        this.auditLogMapper = auditLogMapper;
        this.auditLogControl = auditLogControl;
        this.verificationControl = verificationControl;
        this.exportControl = exportControl;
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

            var recentLogs = await db.AuditLogs.AsNoTracking().OrderByDescending(log => log.SequenceNo).Take(12).ToListAsync(cancellationToken);
            var verifications = await db.AuditVerifications.AsNoTracking().ToListAsync(cancellationToken);
            var reviewedIds = await db.AuditLogReviews.AsNoTracking().Select(review => review.AuditLogId).ToListAsync(cancellationToken);
            var reviewed = reviewedIds.ToHashSet();
            var events = recentLogs.Select(log => ToEvent(log, verifications, reviewed)).ToList();

            var severityCounts = await db.AuditLogs.AsNoTracking()
                .GroupBy(log => log.Severity)
                .Select(group => new { Severity = group.Key, Count = group.Count() })
                .ToListAsync(cancellationToken);

            var eventTypeCounts = await db.AuditLogs.AsNoTracking()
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
                Health:
                [
                    new AuditHealthResponse("Audit Service", "Operational"),
                    new AuditHealthResponse("Audit Database Connection", "Operational"),
                    new AuditHealthResponse("Signature Verification", total == 0 ? "No data" : "Operational"),
                    new AuditHealthResponse("Anchor Verification", latestAnchor is null ? "No anchors" : "Operational"),
                    new AuditHealthResponse("Latest Anchor Creation", latestAnchor?.AnchorTime.ToString("yyyy-MM-dd HH:mm") ?? "-"),
                    new AuditHealthResponse("Last Successful Audit Write", latestLog?.TimestampUtc.ToString("yyyy-MM-dd HH:mm:ss") ?? "-"),
                    new AuditHealthResponse("Pending Audit Writes", "0"),
                    new AuditHealthResponse("Failed Audit Writes", "0"),
                ]));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to load audit overview.");
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Unable to load audit overview." });
        }
    }

    [HttpGet("logs")]
    public async Task<ActionResult<AuditLogListResponse>> GetLogs(
        [FromQuery] DateTimeOffset? from,
        [FromQuery] DateTimeOffset? to,
        [FromQuery] string? actorId,
        [FromQuery] string? actorRole,
        [FromQuery] string? eventType,
        [FromQuery] string? severity,
        [FromQuery] string? targetType,
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 100,
        CancellationToken cancellationToken = default)
    {
        if (!TryParseGuid(actorId, out var parsedActorId)) return BadRequest(new { error = "Invalid actorId." });
        if (!TryParseEnum(eventType, out AuditEventType? parsedEventType)) return BadRequest(new { error = "Invalid eventType." });
        if (!TryParseEnum(severity, out AuditSeverity? parsedSeverity)) return BadRequest(new { error = "Invalid severity." });
        if (!TryParseEnum(targetType, out AuditTargetType? parsedTargetType)) return BadRequest(new { error = "Invalid targetType." });

        var result = await auditLogMapper.QueryAsync(new AuditLogQuery(
            from,
            to,
            parsedActorId,
            string.IsNullOrWhiteSpace(actorRole) ? null : actorRole.Trim().ToUpperInvariant(),
            parsedEventType,
            parsedSeverity,
            parsedTargetType,
            search,
            page,
            pageSize),
            cancellationToken);

        var verifications = await db.AuditVerifications.AsNoTracking().ToListAsync(cancellationToken);
        var reviewed = (await db.AuditLogReviews.AsNoTracking().Select(review => review.AuditLogId).ToListAsync(cancellationToken)).ToHashSet();

        // SFR-7.8: record the bulk log view so extraction is detectable and attributable
        await auditLogControl.AppendAsync(new AuditEventRequest(
            AuditEventType.AUDIT_LOG_VIEWED,
            AuditSeverity.LOW,
            "Auditor viewed the audit log list.",
            new AuditActorContext(GetActorId(), "AUDITOR"),
            new AuditTargetContext(AuditTargetType.AUDIT_LOG, null),
            new AuditMetadataContext(HttpContext.Connection.RemoteIpAddress?.ToString(), Request.Headers.UserAgent.ToString(), null,
                new Dictionary<string, string?> { ["returned"] = result.Items.Count.ToString(), ["page"] = page.ToString() })),
            cancellationToken);

        return Ok(new AuditLogListResponse(result.Items.Select(log => ToEvent(log, verifications, reviewed)).ToList(), result.TotalCount, Math.Max(1, page), Math.Clamp(pageSize, 1, 100)));
    }

    [HttpGet("logs/{auditId}")]
    public async Task<ActionResult<AuditEventResponse>> GetLog(string auditId, CancellationToken cancellationToken)
    {
        var log = await FindAuditLogAsync(auditId, cancellationToken);
        if (log is null) return NotFound(new { error = "Audit log not found." });

        await auditLogControl.AppendAsync(new AuditEventRequest(
            AuditEventType.AUDIT_LOG_VIEWED,
            AuditSeverity.LOW,
            $"Audit log #{log.SequenceNo} viewed.",
            new AuditActorContext(GetActorId(), "AUDITOR"),
            new AuditTargetContext(AuditTargetType.AUDIT_LOG, log.AuditLogId),
            new AuditMetadataContext(SourceIp(), UserAgent(), null, new Dictionary<string, string?>
            {
                ["sequenceNo"] = log.SequenceNo.ToString(),
            })),
            cancellationToken);

        var verifications = await db.AuditVerifications.AsNoTracking().ToListAsync(cancellationToken);
        var reviewed = (await db.AuditLogReviews.AsNoTracking().Select(review => review.AuditLogId).ToListAsync(cancellationToken)).ToHashSet();
        return Ok(ToEvent(log, verifications, reviewed));
    }

    [HttpPost("logs/{auditId}/mark-reviewed")]
    public async Task<ActionResult<AuditEventResponse>> MarkReviewed(string auditId, CancellationToken cancellationToken)
    {
        var log = await FindAuditLogAsync(auditId, cancellationToken);
        if (log is null) return NotFound(new { error = "Audit log not found." });

        var auditorId = GetActorId();
        var existing = await db.AuditLogReviews.FirstOrDefaultAsync(review => review.AuditLogId == log.AuditLogId && review.ReviewedByAuditorId == auditorId, cancellationToken);
        if (existing is null)
        {
            db.AuditLogReviews.Add(new AuditLogReview
            {
                ReviewId = Guid.NewGuid(),
                AuditLogId = log.AuditLogId,
                ReviewedByAuditorId = auditorId,
                ReviewedAt = DateTimeOffset.UtcNow,
                ReviewStatus = "REVIEWED",
                Notes = "Marked as reviewed from audit detail view.",
            });
        }
        else
        {
            existing.ReviewedAt = DateTimeOffset.UtcNow;
            existing.ReviewStatus = "REVIEWED";
            existing.Notes = "Marked as reviewed from audit detail view.";
        }

        await db.SaveChangesAsync(cancellationToken);

        await auditLogControl.AppendAsync(new AuditEventRequest(
            AuditEventType.AUDIT_LOG_VIEWED,
            AuditSeverity.LOW,
            $"Audit log #{log.SequenceNo} manually reviewed.",
            new AuditActorContext(auditorId, "AUDITOR"),
            new AuditTargetContext(AuditTargetType.AUDIT_LOG, log.AuditLogId),
            new AuditMetadataContext(SourceIp(), UserAgent(), null, new Dictionary<string, string?>
            {
                ["reviewStatus"] = "REVIEWED",
                ["sequenceNo"] = log.SequenceNo.ToString(),
            })),
            cancellationToken);

        var verifications = await db.AuditVerifications.AsNoTracking().ToListAsync(cancellationToken);
        var reviewed = (await db.AuditLogReviews.AsNoTracking().Select(review => review.AuditLogId).ToListAsync(cancellationToken)).ToHashSet();
        return Ok(ToEvent(log, verifications, reviewed));
    }

    [HttpGet("integrity/summary")]
    public async Task<ActionResult<AuditIntegritySummaryDto>> GetIntegritySummary(CancellationToken cancellationToken)
    {
        return Ok(await verificationControl.GetSummaryAsync(cancellationToken));
    }

    [HttpGet("verifications")]
    public async Task<ActionResult<IReadOnlyList<AuditVerificationRecordDto>>> GetVerifications(CancellationToken cancellationToken)
    {
        return Ok(await verificationControl.GetHistoryAsync(cancellationToken));
    }

    [HttpPost("verifications")]
    public async Task<ActionResult<AuditVerificationDetailDto>> RunVerification([FromBody] AuditVerificationRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var result = await verificationControl.RunAsync(request, GetActorId(), cancellationToken);
            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpGet("verifications/{verificationId:guid}")]
    public async Task<ActionResult<AuditVerificationDetailDto>> GetVerification(Guid verificationId, CancellationToken cancellationToken)
    {
        var result = await verificationControl.GetAsync(verificationId, cancellationToken);
        return result is null ? NotFound(new { error = "Verification not found." }) : Ok(result);
    }

    [HttpGet("verifications/{verificationId:guid}/report")]
    public async Task<IActionResult> DownloadVerificationReport(Guid verificationId, CancellationToken cancellationToken)
    {
        var report = await verificationControl.GetReportAsync(verificationId, cancellationToken);
        if (report is null) return NotFound(new { error = "Verification not found." });
        var json = JsonSerializer.Serialize(report, new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true });
        return File(Encoding.UTF8.GetBytes(json), "application/json", $"aegisvault-verification-{verificationId:N}.json");
    }

    [HttpGet("exports/preview")]
    public async Task<ActionResult<AuditExportPreviewDto>> PreviewExport([FromQuery] AuditExportRequest request, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await exportControl.PreviewAsync(request, cancellationToken));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpPost("exports")]
    public async Task<ActionResult<AuditExportDetailDto>> GenerateExport([FromBody] AuditExportRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var result = await exportControl.GenerateAsync(request, GetActorId(), SourceIp(), UserAgent(), cancellationToken);
            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            // SFR-7.8: export rate limit reached
            return StatusCode(StatusCodes.Status429TooManyRequests, new { error = ex.Message });
        }
    }

    [HttpGet("exports")]
    public async Task<ActionResult<IReadOnlyList<AuditExportRecordDto>>> GetExports(CancellationToken cancellationToken)
    {
        return Ok(await exportControl.GetHistoryAsync(cancellationToken));
    }

    [HttpGet("exports/{exportId:guid}")]
    public async Task<ActionResult<AuditExportDetailDto>> GetExport(Guid exportId, CancellationToken cancellationToken)
    {
        var result = await exportControl.GetAsync(exportId, cancellationToken);
        return result is null ? NotFound(new { error = "Export not found." }) : Ok(result);
    }

    [HttpGet("exports/{exportId:guid}/download")]
    public async Task<IActionResult> DownloadExport(Guid exportId, CancellationToken cancellationToken)
    {
        var result = await exportControl.DownloadAsync(exportId, GetActorId(), SourceIp(), UserAgent(), cancellationToken);
        if (result is null) return NotFound(new { error = "Export is not ready, has expired, or was not found." });
        return File(result.Bytes, "application/json", result.FileName);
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
        var value = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? User.FindFirst("sub")?.Value;
        return Guid.TryParse(value, out var id) ? id : Guid.Empty;
    }

    private string? SourceIp() => HttpContext.Connection.RemoteIpAddress?.ToString();
    private string? UserAgent() => Request.Headers.UserAgent.ToString();

    private static bool TryParseGuid(string? value, out Guid? result)
    {
        result = null;
        if (string.IsNullOrWhiteSpace(value)) return true;
        if (!Guid.TryParse(value, out var parsed)) return false;
        result = parsed;
        return true;
    }

    private static bool TryParseEnum<TEnum>(string? value, out TEnum? result)
        where TEnum : struct
    {
        result = null;
        if (string.IsNullOrWhiteSpace(value)) return true;
        if (!Enum.TryParse<TEnum>(value, ignoreCase: true, out var parsed)) return false;
        result = parsed;
        return true;
    }

    private static AuditEventResponse ToEvent(AuditLog log, IReadOnlyList<AuditVerification> verifications, IReadOnlySet<Guid> reviewedIds)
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
            Review: reviewedIds.Contains(log.AuditLogId) ? "Reviewed" : "Unreviewed",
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
    private static string FormatEnumLabel(string value) => string.Join(' ', value.Split('_', StringSplitOptions.RemoveEmptyEntries).Select(part => part.Length == 0 ? part : char.ToUpperInvariant(part[0]) + part[1..].ToLowerInvariant()));
    private static string FormatActor(Guid actorId) => $"USR-0x{actorId.ToString("N")[..4]}";
    private static string ShortHash(string? hash) => string.IsNullOrWhiteSpace(hash) ? "-" : hash.Length <= 16 ? hash : $"{hash[..12]}...{hash[^4..]}";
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

public sealed record AuditLogListResponse(IReadOnlyList<AuditEventResponse> Items, int Total, int Page, int PageSize);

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
