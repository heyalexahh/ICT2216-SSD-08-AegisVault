using System.Security.Claims;
using System.Text;
using System.Text.Json;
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
    private readonly ILogger<AuditController> logger;
    private readonly AuditIntegrityControl integrityControl;
    private readonly AuditEvidenceExportControl exportControl;

    public AuditController(AuditDbContext db, ILogger<AuditController> logger, AuditIntegrityControl integrityControl, AuditEvidenceExportControl exportControl)
    {
        this.db = db;
        this.logger = logger;
        this.integrityControl = integrityControl;
        this.exportControl = exportControl;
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
            var reviews = await GetReviewsForAuditorAsync(GetActorId(), cancellationToken);
            var events = recentLogs.Select(log => ToEvent(log, verifications, reviews)).ToList();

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
    public async Task<ActionResult<AuditLogListResponse>> GetLogs(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 100,
        [FromQuery] string? search = null,
        [FromQuery] DateTimeOffset? from = null,
        [FromQuery] DateTimeOffset? to = null,
        [FromQuery] Guid? actor = null,
        [FromQuery] string? actorRole = null,
        [FromQuery] string? eventType = null,
        [FromQuery] string? severity = null,
        [FromQuery] string? result = null,
        [FromQuery] string? integrityStatus = null,
        CancellationToken cancellationToken = default)
    {
        if (page < 1) return BadRequest(new { error = "Page must be 1 or greater." });
        if (pageSize < 1) return BadRequest(new { error = "Page size must be 1 or greater." });
        var safePageSize = Math.Min(pageSize, 100);

        if (!TryParseAuditEventType(eventType, out var parsedEventType, out var eventTypeError)) return BadRequest(new { error = eventTypeError });
        if (!TryParseAuditSeverity(severity, out var parsedSeverity, out var severityError)) return BadRequest(new { error = severityError });

        var query = db.AuditLogs.AsNoTracking().AsQueryable();
        if (from is not null) query = query.Where(log => log.TimestampUtc >= from);
        if (to is not null) query = query.Where(log => log.TimestampUtc <= to);
        if (actor is not null) query = query.Where(log => log.ActorId == actor.Value);
        if (!string.IsNullOrWhiteSpace(actorRole)) query = query.Where(log => log.ActorRole == actorRole.ToUpperInvariant());
        if (parsedEventType is not null) query = query.Where(log => log.EventType == parsedEventType.Value);
        if (parsedSeverity is not null) query = query.Where(log => log.Severity == parsedSeverity.Value);
        if (!string.IsNullOrWhiteSpace(result))
        {
            var normalizedResult = result.Trim();
            if (!normalizedResult.Equals("Successful", StringComparison.OrdinalIgnoreCase) && !normalizedResult.Equals("Failed", StringComparison.OrdinalIgnoreCase))
            {
                return BadRequest(new { error = "Result must be Successful or Failed." });
            }

            query = query.Where(log => IsFailureEvent(log.EventType) == normalizedResult.Equals("Failed", StringComparison.OrdinalIgnoreCase));
        }

        var logs = await query
            .OrderByDescending(log => log.SequenceNo)
            .ToListAsync(cancellationToken);
        var verifications = await db.AuditVerifications.AsNoTracking().ToListAsync(cancellationToken);
        var reviews = await GetReviewsForAuditorAsync(GetActorId(), cancellationToken);
        var events = logs.Select(log => ToEvent(log, verifications, reviews)).ToList();
        if (!string.IsNullOrWhiteSpace(search))
        {
            events = events.Where(item => AuditEventMatchesSearch(item, search)).ToList();
        }

        if (!string.IsNullOrWhiteSpace(integrityStatus))
        {
            var normalized = integrityStatus.Trim();
            if (!new[] { "Verified", "Not Yet Verified", "Failed" }.Contains(normalized, StringComparer.OrdinalIgnoreCase))
            {
                return BadRequest(new { error = "Integrity status must be Verified, Not Yet Verified or Failed." });
            }

            events = events.Where(item => item.Chain.Equals(normalized, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        var total = events.Count;
        var pageItems = events
            .Skip((page - 1) * safePageSize)
            .Take(safePageSize)
            .ToList();

        return Ok(new AuditLogListResponse(pageItems, total, page, safePageSize));
    }

    [HttpGet("logs/{auditId}")]
    public async Task<ActionResult<AuditEventResponse>> GetLog(string auditId, CancellationToken cancellationToken)
    {
        var log = await FindAuditLogAsync(auditId, cancellationToken);
        if (log is null) return NotFound(new { error = "Audit log not found." });

        var verifications = await db.AuditVerifications.AsNoTracking().ToListAsync(cancellationToken);
        var reviews = await GetReviewsForAuditorAsync(GetActorId(), cancellationToken);
        return Ok(ToEvent(log, verifications, reviews));
    }

    [HttpPost("logs/{auditId}/reviews")]
    public async Task<ActionResult<AuditEventResponse>> MarkReviewed(string auditId, [FromBody] AuditLogReviewRequest? request, CancellationToken cancellationToken)
    {
        var log = await FindAuditLogAsync(auditId, cancellationToken);
        if (log is null) return NotFound(new { error = "Audit log not found." });

        var now = DateTimeOffset.UtcNow;
        var auditorId = GetActorId();
        if (auditorId == Guid.Empty) return Unauthorized();

        await db.Database.ExecuteSqlInterpolatedAsync($@"
            INSERT INTO audit.audit_log_reviews (
                review_id,
                audit_log_id,
                reviewed_by_auditor_id,
                reviewed_at,
                review_status,
                notes
            )
            VALUES (
                {Guid.NewGuid()},
                {log.AuditLogId},
                {auditorId},
                {now},
                {"REVIEWED"},
                {request?.Notes}
            )
            ON CONFLICT (audit_log_id, reviewed_by_auditor_id)
            DO UPDATE SET
                reviewed_at = EXCLUDED.reviewed_at,
                review_status = EXCLUDED.review_status,
                notes = COALESCE(EXCLUDED.notes, audit.audit_log_reviews.notes)", cancellationToken);

        var verifications = await db.AuditVerifications.AsNoTracking().ToListAsync(cancellationToken);
        var reviews = await GetReviewsForAuditorAsync(auditorId, cancellationToken);
        return Ok(ToEvent(log, verifications, reviews));
    }

    [HttpPost("logs/{auditId}/mark-reviewed")]
    public Task<ActionResult<AuditEventResponse>> MarkReviewedLegacy(string auditId, [FromBody] AuditLogReviewRequest? request, CancellationToken cancellationToken)
    {
        return MarkReviewed(auditId, request, cancellationToken);
    }

    [HttpGet("logs/{auditId}/reviews")]
    public async Task<ActionResult<IReadOnlyList<AuditLogReviewResponse>>> GetReviews(string auditId, CancellationToken cancellationToken)
    {
        var log = await FindAuditLogAsync(auditId, cancellationToken);
        if (log is null) return NotFound(new { error = "Audit log not found." });

        var reviews = await db.AuditLogReviews
            .AsNoTracking()
            .Where(review => review.AuditLogId == log.AuditLogId)
            .OrderByDescending(review => review.ReviewedAt)
            .Select(review => new AuditLogReviewResponse(
                review.ReviewId,
                review.AuditLogId,
                review.ReviewedByAuditorId,
                review.ReviewedAt,
                review.ReviewStatus,
                review.Notes))
            .ToListAsync(cancellationToken);

        return Ok(reviews);
    }

    [HttpGet("verifications")]
    public async Task<ActionResult<IReadOnlyList<AuditVerificationResponse>>> GetVerifications(CancellationToken cancellationToken)
    {
        var rows = await db.AuditVerifications.AsNoTracking().OrderByDescending(item => item.VerificationTime).Take(20).ToListAsync(cancellationToken);
        var firstSequence = await db.AuditLogs.AsNoTracking().MinAsync(log => (long?)log.SequenceNo, cancellationToken);
        var latestSequence = await db.AuditLogs.AsNoTracking().MaxAsync(log => (long?)log.SequenceNo, cancellationToken);
        return Ok(rows.Select(item => new AuditVerificationResponse(
            VerificationId: item.VerificationId,
            Reference: $"VER-{item.VerificationTime:yyyyMMdd}-{item.VerificationId.ToString()[..8]}",
            StartedBy: FormatActor(item.VerifiedByAuditorId),
            Scope: FormatVerificationScope(item, firstSequence, latestSequence),
            Range: FormatRange(item.FirstSequenceNo, item.LastSequenceNo),
            StartTime: item.VerificationTime,
            Duration: item.CompletedAt is null ? "-" : FormatDuration(item.CompletedAt.Value - item.VerificationTime),
            Result: item.VerificationResult == AuditVerificationResult.VALID ? "Passed" : item.VerificationResult.ToString(),
            FailedSequence: item.FailedSequenceNo?.ToString() ?? "-")).ToList());
    }

    [HttpGet("integrity/summary")]
    public async Task<ActionResult<AuditIntegritySummaryDto>> GetIntegritySummary(CancellationToken cancellationToken)
    {
        return Ok(await integrityControl.GetSummaryAsync(cancellationToken));
    }

    [HttpPost("verifications")]
    public async Task<ActionResult<AuditVerificationDetailDto>> RunVerification([FromBody] AuditVerificationRequest request, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await integrityControl.RunVerificationAsync(request, GetActorId(), cancellationToken));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpGet("verifications/{verificationId:guid}")]
    public async Task<ActionResult<AuditVerificationDetailDto>> GetVerification(Guid verificationId, CancellationToken cancellationToken)
    {
        var result = await integrityControl.GetVerificationAsync(verificationId, cancellationToken);
        return result is null ? NotFound(new { error = "Verification record not found." }) : Ok(result);
    }

    [HttpGet("verifications/{verificationId:guid}/report")]
    public async Task<IActionResult> DownloadVerificationReport(Guid verificationId, CancellationToken cancellationToken)
    {
        var report = await integrityControl.GetReportAsync(verificationId, cancellationToken);
        if (report is null) return NotFound(new { error = "Verification report not found." });

        var json = JsonSerializer.Serialize(report, new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            WriteIndented = true,
        });
        return File(Encoding.UTF8.GetBytes(json), "application/json", $"{report.Reference}.json");
    }

    [HttpGet("exports/preview")]
    public async Task<ActionResult<AuditExportPreviewDto>> PreviewExport(
        [FromQuery] DateTimeOffset? from,
        [FromQuery] DateTimeOffset? to,
        [FromQuery] string? category,
        [FromQuery] string? severity,
        [FromQuery] string format = "JSON",
        [FromQuery] string? purpose = null,
        [FromQuery] string? caseRef = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return Ok(await exportControl.PreviewAsync(new AuditExportFilterDto(from, to, category, severity, format, purpose, caseRef), cancellationToken));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to preview audit export.");
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Unable to preview audit export." });
        }
    }

    [HttpPost("exports")]
    public async Task<ActionResult<AuditExportDetailDto>> CreateExport([FromBody] AuditExportCreateRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var result = await exportControl.CreateAsync(request, GetActorId(), cancellationToken);
            return CreatedAtAction(nameof(GetExport), new { exportId = result.ExportId }, result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (InvalidOperationException)
        {
            return Unauthorized();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to create audit export.");
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Unable to create audit export." });
        }
    }

    [HttpGet("exports")]
    public async Task<ActionResult<IReadOnlyList<AuditExportHistoryDto>>> GetExports(CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await exportControl.GetHistoryAsync(cancellationToken));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to load audit exports.");
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Unable to load audit exports." });
        }
    }

    [HttpGet("exports/{exportId:guid}")]
    public async Task<ActionResult<AuditExportDetailDto>> GetExport(Guid exportId, CancellationToken cancellationToken)
    {
        try
        {
            var result = await exportControl.GetExportAsync(exportId, cancellationToken);
            return result is null ? NotFound(new { error = "Audit export not found." }) : Ok(result);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to load audit export {ExportId}.", exportId);
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Unable to load audit export." });
        }
    }

    [HttpGet("exports/{exportId:guid}/download")]
    public async Task<IActionResult> DownloadExport(Guid exportId, CancellationToken cancellationToken)
    {
        try
        {
            var result = await exportControl.DownloadAsync(exportId, GetActorId(), cancellationToken);
            if (result is null) return NotFound(new { error = "Audit export not found." });
            if (result.Status == AuditExportStatus.EXPIRED) return StatusCode(StatusCodes.Status410Gone, new { error = "Audit export has expired." });
            if (result.Status != AuditExportStatus.READY) return Conflict(new { error = $"Audit export is {result.Status}." });

            return File(result.Bytes!, result.ContentType!, result.FileName);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to download audit export {ExportId}.", exportId);
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Unable to download audit export." });
        }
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

    private async Task<IReadOnlyDictionary<Guid, AuditLogReview>> GetReviewsForAuditorAsync(Guid auditorId, CancellationToken cancellationToken)
    {
        if (auditorId == Guid.Empty) return new Dictionary<Guid, AuditLogReview>();

        return await db.AuditLogReviews
            .AsNoTracking()
            .Where(review => review.ReviewedByAuditorId == auditorId)
            .ToDictionaryAsync(review => review.AuditLogId, cancellationToken);
    }

    private static AuditEventResponse ToEvent(AuditLog log, IReadOnlyList<AuditVerification> verifications, IReadOnlyDictionary<Guid, AuditLogReview> reviews)
    {
        var verification = verifications
            .Where(item =>
            item.FirstSequenceNo <= log.SequenceNo &&
            item.LastSequenceNo >= log.SequenceNo &&
            item.VerificationResult != AuditVerificationResult.PENDING)
            .OrderByDescending(item => item.CompletedAt ?? item.VerificationTime)
            .FirstOrDefault();
        var chain = verification is null
            ? "Not Yet Verified"
            : verification.VerificationResult == AuditVerificationResult.VALID ? "Verified" : "Failed";
        reviews.TryGetValue(log.AuditLogId, out var review);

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
            Review: review is null ? "Unreviewed" : "Reviewed",
            PreviousHash: ShortHash(log.PreviousHash),
            EntryHash: ShortHash(log.EntryHash),
            EventSummary: log.EventSummary,
            TargetEntityType: log.TargetType?.ToString(),
            TargetEntityId: log.TargetId,
            SignatureStatus: "Stored",
            SigningKeyId: log.SigningKeyId,
            AnchorReference: log.AnchorId is null ? null : $"ANC-{log.AnchorId.Value.ToString()[..8]}",
            LatestIntegrityVerificationResult: verification?.VerificationResult.ToString(),
            ReviewStatus: review?.ReviewStatus ?? "UNREVIEWED",
            ReviewedAt: review?.ReviewedAt);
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
        return IsFailureEvent(eventType) ? "Failed" : "Successful";
    }

    private static bool IsFailureEvent(AuditEventType eventType)
    {
        var name = eventType.ToString();
        return name.Contains("FAILURE") || name.Contains("FAILED") || name.Contains("REJECTED");
    }

    private static bool AuditEventMatchesSearch(AuditEventResponse item, string search)
    {
        var term = search.Trim();
        if (term.Length == 0) return true;

        return SearchContains(item.Id, term)
            || SearchContains(item.Sequence.ToString(), term)
            || SearchContains($"Audit #{item.Sequence}", term)
            || SearchContains(item.Actor, term)
            || SearchContains(item.Role, term)
            || SearchContains(item.EventType, term)
            || SearchContains(item.Category, term)
            || SearchContains(item.Target, term)
            || SearchContains(item.Severity, term)
            || SearchContains(item.Result, term)
            || SearchContains(item.Chain, term)
            || SearchContains(item.Review, term)
            || SearchContains(item.EventSummary, term)
            || SearchContains(item.TargetEntityType, term)
            || SearchContains(item.TargetEntityId?.ToString(), term)
            || SearchContains(item.PreviousHash, term)
            || SearchContains(item.EntryHash, term);
    }

    private static bool SearchContains(string? value, string term)
    {
        return !string.IsNullOrWhiteSpace(value)
            && value.Contains(term, StringComparison.OrdinalIgnoreCase);
    }

    private static bool TryParseAuditEventType(string? value, out AuditEventType? eventType, out string? error)
    {
        eventType = null;
        error = null;
        if (string.IsNullOrWhiteSpace(value)) return true;
        if (Enum.TryParse<AuditEventType>(value.Trim(), ignoreCase: true, out var parsed))
        {
            eventType = parsed;
            return true;
        }

        error = "Invalid audit event type.";
        return false;
    }

    private static bool TryParseAuditSeverity(string? value, out AuditSeverity? severity, out string? error)
    {
        severity = null;
        error = null;
        if (string.IsNullOrWhiteSpace(value)) return true;
        if (Enum.TryParse<AuditSeverity>(value.Trim(), ignoreCase: true, out var parsed))
        {
            severity = parsed;
            return true;
        }

        error = "Invalid audit severity.";
        return false;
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

    private static string FormatVerificationScope(AuditVerification verification, long? firstSequence, long? latestSequence)
    {
        if (verification.FirstSequenceNo is null || verification.LastSequenceNo is null) return "No data";
        if (verification.FirstSequenceNo == verification.LastSequenceNo) return "Single entry";
        if (verification.FirstSequenceNo == firstSequence && verification.LastSequenceNo == latestSequence) return "Entire Chain";
        return "Range";
    }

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
    string EntryHash,
    string EventSummary,
    string? TargetEntityType,
    Guid? TargetEntityId,
    string? SignatureStatus,
    string? SigningKeyId,
    string? AnchorReference,
    string? LatestIntegrityVerificationResult,
    string ReviewStatus,
    DateTimeOffset? ReviewedAt);

public sealed record AuditLogReviewRequest(string? Notes);

public sealed record AuditLogReviewResponse(
    Guid ReviewId,
    Guid AuditId,
    Guid ReviewedByAuditorId,
    DateTimeOffset ReviewedAt,
    string ReviewStatus,
    string? Notes);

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
    Guid VerificationId,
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
