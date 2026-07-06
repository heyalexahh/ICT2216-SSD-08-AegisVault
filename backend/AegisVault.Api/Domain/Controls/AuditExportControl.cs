using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using AegisVault.Api.Data.UnitOfWork;
using AegisVault.Api.Domain.Entities.Audit;
using AegisVault.Api.Domain.Services;
using Microsoft.EntityFrameworkCore;

namespace AegisVault.Api.Domain.Controls;

public sealed class AuditExportControl
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
    };

    private static readonly Regex SafeText = new(@"^[\w\s\-:./#()]+$", RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(200));

    private readonly AuditDbContext db;
    private readonly AuditLogControl auditLogControl;
<<<<<<< HEAD
    private readonly iAuditHashingService hashing;
    private readonly iAuditSigningService signing;
    private readonly int _exportsPerHour;
=======
    private readonly IAuditHashingService hashing;
    private readonly IAuditSigningService signing;
>>>>>>> origin/dev

    public AuditExportControl(
        AuditDbContext db,
        AuditLogControl auditLogControl,
<<<<<<< HEAD
        iAuditHashingService hashing,
        iAuditSigningService signing,
        IConfiguration? configuration = null)
=======
        IAuditHashingService hashing,
        IAuditSigningService signing)
>>>>>>> origin/dev
    {
        this.db = db;
        this.auditLogControl = auditLogControl;
        this.hashing = hashing;
        this.signing = signing;
<<<<<<< HEAD
        _exportsPerHour = int.TryParse(configuration?["Audit:ExportsPerHour"], out var n) && n > 0 ? n : 10;
=======
>>>>>>> origin/dev
    }

    public async Task<AuditExportPreviewDto> PreviewAsync(AuditExportRequest request, CancellationToken cancellationToken)
    {
        Validate(request);
        var filter = Normalize(request);
        var logs = await BuildLogQuery(filter).OrderBy(log => log.SequenceNo).ToListAsync(cancellationToken);
        var anchors = await GetAnchorsForLogsAsync(logs, cancellationToken);
        return new AuditExportPreviewDto(
            logs.Count,
            logs.FirstOrDefault()?.SequenceNo,
            logs.LastOrDefault()?.SequenceNo,
            logs.Count(log => log.Ed25519Signature.Length > 0),
            anchors.Count,
            EstimateSize(logs.Count, anchors.Count),
            filter);
    }

    public async Task<AuditExportDetailDto> GenerateAsync(AuditExportRequest request, Guid auditorId, string? sourceIp, string? userAgent, CancellationToken cancellationToken)
    {
        Validate(request);
        var filter = Normalize(request);
        var requestedAt = DateTimeOffset.UtcNow;
<<<<<<< HEAD

        // SFR-7.8: rate-limit exports per auditor so bulk extraction is bounded and detectable
        var since = requestedAt.AddHours(-1);
        var recentExports = await db.AuditExports.AsNoTracking()
            .CountAsync(e => e.ExportedByAuditorId == auditorId && e.ExportTime >= since, cancellationToken);
        if (recentExports >= _exportsPerHour)
        {
            throw new InvalidOperationException("Export rate limit reached. Try again later.");
        }

=======
>>>>>>> origin/dev
        var exportId = Guid.NewGuid();

        await auditLogControl.AppendAsync(new AuditEventRequest(
            AuditEventType.AUDIT_EXPORT_REQUESTED,
            AuditSeverity.MEDIUM,
            "Audit evidence export requested.",
            new AuditActorContext(auditorId, "AUDITOR"),
            new AuditTargetContext(AuditTargetType.AUDIT_EXPORT, exportId),
            new AuditMetadataContext(sourceIp, userAgent, null, new Dictionary<string, string?>
            {
                ["exportId"] = exportId.ToString(),
                ["purpose"] = filter.Purpose,
                ["caseRef"] = filter.CaseRef,
                ["format"] = filter.Format,
            })),
            cancellationToken);

        var logs = await BuildLogQuery(filter).OrderBy(log => log.SequenceNo).ToListAsync(cancellationToken);
        var anchors = await GetAnchorsForLogsAsync(logs, cancellationToken);
        var filterJson = JsonSerializer.Serialize(filter, JsonOptions);
        var filterHash = hashing.Sha256Hex(filterJson);
        var expiresAt = requestedAt.AddDays(30);

        var packageWithoutHash = BuildPackage(exportId, auditorId, requestedAt, filter, filterHash, logs, anchors, expiresAt, exportFileHash: null, exportSignature: null);
        var contentWithoutHash = JsonSerializer.Serialize(packageWithoutHash, JsonOptions);
        var fileHash = hashing.Sha256Hex(contentWithoutHash);
        var exportSignature = Convert.ToBase64String(signing.Sign(fileHash));
        var package = BuildPackage(exportId, auditorId, requestedAt, filter, filterHash, logs, anchors, expiresAt, fileHash, exportSignature);
        var packageJson = JsonSerializer.Serialize(package, JsonOptions);
        var completedAt = DateTimeOffset.UtcNow;

        var export = new AuditExport
        {
            ExportId = exportId,
            StartAuditLogId = logs.FirstOrDefault()?.AuditLogId,
            EndAuditLogId = logs.LastOrDefault()?.AuditLogId,
            FirstSequenceNo = logs.FirstOrDefault()?.SequenceNo,
            LastSequenceNo = logs.LastOrDefault()?.SequenceNo,
            ExportTime = requestedAt,
            ExportedByAuditorId = auditorId,
            FilterHash = filterHash,
            Purpose = filter.Purpose,
            CaseRef = filter.CaseRef,
            FilterJson = filterJson,
            EntryCount = logs.Count,
            SignatureCount = logs.Count(log => log.Ed25519Signature.Length > 0),
            AnchorCount = anchors.Count,
            ExportFileHash = fileHash,
            ExportSignature = exportSignature,
            ExportFormat = AuditExportFormat.JSON,
            ExportStatus = AuditExportStatus.COMPLETED,
            CreatedAt = requestedAt,
            CompletedAt = completedAt,
            ExpiresAt = expiresAt,
        };

        db.AuditExports.Add(export);
        await db.SaveChangesAsync(cancellationToken);

        await auditLogControl.AppendAsync(new AuditEventRequest(
            AuditEventType.AUDIT_EXPORT_COMPLETED,
            AuditSeverity.MEDIUM,
            "Audit evidence export completed.",
            new AuditActorContext(auditorId, "AUDITOR"),
            new AuditTargetContext(AuditTargetType.AUDIT_EXPORT, exportId),
            new AuditMetadataContext(sourceIp, userAgent, null, new Dictionary<string, string?>
            {
                ["exportId"] = exportId.ToString(),
                ["recordCount"] = logs.Count.ToString(),
                ["exportFileHash"] = fileHash,
            })),
            cancellationToken);

        return ToDetail(export, packageJson);
    }

    public async Task<IReadOnlyList<AuditExportRecordDto>> GetHistoryAsync(CancellationToken cancellationToken)
    {
        var rows = await db.AuditExports.AsNoTracking().OrderByDescending(item => item.ExportTime).Take(50).ToListAsync(cancellationToken);
        return rows.Select(ToRecord).ToList();
    }

    public async Task<AuditExportDetailDto?> GetAsync(Guid exportId, CancellationToken cancellationToken)
    {
        var export = await db.AuditExports.AsNoTracking().FirstOrDefaultAsync(item => item.ExportId == exportId, cancellationToken);
        return export is null ? null : ToDetail(export, null);
    }

    public async Task<AuditExportDownloadDto?> DownloadAsync(Guid exportId, Guid auditorId, string? sourceIp, string? userAgent, CancellationToken cancellationToken)
    {
        var export = await db.AuditExports.AsNoTracking().FirstOrDefaultAsync(item => item.ExportId == exportId, cancellationToken);
        if (export is null || export.ExportStatus != AuditExportStatus.COMPLETED || export.ExpiresAt <= DateTimeOffset.UtcNow)
        {
            return null;
        }

        var filter = DeserializeFilter(export.FilterJson);
<<<<<<< HEAD
        // clamp regeneration to the sequence range recorded at creation. rows are INSERT-only,
        // so the download stays byte-identical to what was hashed even after newer rows match the filter
        var logQuery = BuildLogQuery(filter);
        if (export.FirstSequenceNo is not null) logQuery = logQuery.Where(log => log.SequenceNo >= export.FirstSequenceNo);
        if (export.LastSequenceNo is not null) logQuery = logQuery.Where(log => log.SequenceNo <= export.LastSequenceNo);
        var logs = await logQuery.OrderBy(log => log.SequenceNo).ToListAsync(cancellationToken);
=======
        var logs = await BuildLogQuery(filter).OrderBy(log => log.SequenceNo).ToListAsync(cancellationToken);
>>>>>>> origin/dev
        var anchors = await GetAnchorsForLogsAsync(logs, cancellationToken);
        var package = BuildPackage(export.ExportId, export.ExportedByAuditorId, export.ExportTime, filter, export.FilterHash ?? "", logs, anchors, export.ExpiresAt ?? export.ExportTime, export.ExportFileHash, export.ExportSignature);
        var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(package, JsonOptions));

        await auditLogControl.AppendAsync(new AuditEventRequest(
            AuditEventType.AUDIT_EXPORT_DOWNLOADED,
            AuditSeverity.MEDIUM,
            "Audit evidence export downloaded.",
            new AuditActorContext(auditorId, "AUDITOR"),
            new AuditTargetContext(AuditTargetType.AUDIT_EXPORT, exportId),
            new AuditMetadataContext(sourceIp, userAgent, null, new Dictionary<string, string?>
            {
                ["exportId"] = exportId.ToString(),
                ["exportFileHash"] = export.ExportFileHash,
            })),
            cancellationToken);

        return new AuditExportDownloadDto($"aegisvault-audit-export-{export.ExportTime:yyyyMMdd}-{export.ExportId.ToString()[..8]}.json", bytes);
    }

    private IQueryable<AuditLog> BuildLogQuery(AuditExportFilterDto filter)
    {
        IQueryable<AuditLog> query = db.AuditLogs.AsNoTracking();
        if (filter.From is not null) query = query.Where(log => log.TimestampUtc >= filter.From.Value);
        if (filter.To is not null) query = query.Where(log => log.TimestampUtc <= filter.To.Value);
        if (Enum.TryParse<AuditSeverity>(filter.Severity, ignoreCase: true, out var severity))
        {
            query = severity switch
            {
                AuditSeverity.LOW => query,
                AuditSeverity.MEDIUM => query.Where(log => log.Severity == AuditSeverity.MEDIUM || log.Severity == AuditSeverity.HIGH || log.Severity == AuditSeverity.CRITICAL),
                AuditSeverity.HIGH => query.Where(log => log.Severity == AuditSeverity.HIGH || log.Severity == AuditSeverity.CRITICAL),
                AuditSeverity.CRITICAL => query.Where(log => log.Severity == AuditSeverity.CRITICAL),
                _ => query,
            };
        }

        if (!string.IsNullOrWhiteSpace(filter.Category))
        {
            var category = filter.Category.Trim();
            var eventTypes = EventTypesForCategory(category);
            if (eventTypes.Length > 0)
            {
                query = query.Where(log => eventTypes.Contains(log.EventType));
            }
            else if (string.Equals(category, "System", StringComparison.OrdinalIgnoreCase))
            {
                var categorized = AllCategorizedEventTypes();
                query = query.Where(log => !categorized.Contains(log.EventType));
            }
        }

        return query;
    }

    private async Task<IReadOnlyList<AuditAnchor>> GetAnchorsForLogsAsync(IReadOnlyList<AuditLog> logs, CancellationToken cancellationToken)
    {
        if (logs.Count == 0) return [];
        var first = logs.First().SequenceNo;
        var last = logs.Last().SequenceNo;
        return await db.AuditAnchors.AsNoTracking()
            .Where(anchor => anchor.LastSequenceNo >= first && anchor.FirstSequenceNo <= last)
            .OrderBy(anchor => anchor.AnchorHeight)
            .ToListAsync(cancellationToken);
    }

    private object BuildPackage(Guid exportId, Guid auditorId, DateTimeOffset requestedAt, AuditExportFilterDto filter, string filterHash, IReadOnlyList<AuditLog> logs, IReadOnlyList<AuditAnchor> anchors, DateTimeOffset downloadExpiresAt, string? exportFileHash, string? exportSignature)
    {
        return new
        {
            manifest = new
            {
                exportId,
                requestedByActorId = auditorId,
                requestedAt,
                filterHash,
                firstSequenceNo = logs.FirstOrDefault()?.SequenceNo,
                lastSequenceNo = logs.LastOrDefault()?.SequenceNo,
                recordCount = logs.Count,
                signatureCount = logs.Count(log => log.Ed25519Signature.Length > 0),
                anchorCount = anchors.Count,
                exportFileHash,
                exportSignature,
                downloadExpiresAt,
                purpose = filter.Purpose,
                caseRef = filter.CaseRef,
            },
            auditLogs = logs.Select(log => new
            {
                sequenceNo = log.SequenceNo,
                log.ActorId,
                log.ActorRole,
                eventType = log.EventType.ToString(),
                severity = log.Severity.ToString(),
                targetEntityType = log.TargetType?.ToString(),
                targetEntityId = log.TargetId,
                eventSummary = log.EventSummary,
                payloadHash = log.PayloadHash,
                sourceIpHash = log.SourceIpHash,
                userAgentHash = log.UserAgentHash,
                createdAt = log.TimestampUtc,
                previousHash = log.PreviousHash,
                entryHash = log.EntryHash,
                currentHash = log.EntryHash,
                ed25519Signature = Convert.ToBase64String(log.Ed25519Signature),
                log.SigningKeyId,
            }),
            anchors = anchors.Select(anchor => new
            {
                anchorId = anchor.AnchorId,
                anchorHeight = anchor.AnchorHeight,
                firstSequenceNo = anchor.FirstSequenceNo,
                lastSequenceNo = anchor.LastSequenceNo,
                auditTipHash = anchor.AuditTipHash,
                previousAnchorHash = anchor.PrevAnchorHash,
                nonce = anchor.PowNonce,
                difficultyBits = anchor.DifficultyBits,
                blockHash = anchor.AnchorHash,
                minedAt = anchor.AnchorTime,
            }),
            verificationInstructions = new[]
            {
                "Sort auditLogs by sequenceNo and check that sequence values are contiguous.",
                "For each row, verify previousHash equals the prior row currentHash.",
                "Recompute the canonical audit entry hash from immutable fields and compare it to currentHash.",
                "Verify ed25519Signature against currentHash and signingKeyId.",
                "Confirm anchor ranges cover the exported sequence range and anchor tip hashes match the covered log tip.",
                "Recompute the package hash and compare it to manifest.exportFileHash.",
            },
        };
    }

    private void Validate(AuditExportRequest request)
    {
        if (request.From is not null && request.To is not null && request.From > request.To)
        {
            throw new ArgumentException("From date must be before or equal to to date.");
        }

        ValidateSafeText(request.Purpose, "Purpose", 1, 120);
        ValidateSafeText(request.CaseRef, "Case reference", 0, 80);
        if (!string.IsNullOrWhiteSpace(request.Severity) && !Enum.TryParse<AuditSeverity>(request.Severity, true, out _))
        {
            throw new ArgumentException("Unsupported severity value.");
        }

        if (!string.IsNullOrWhiteSpace(request.Category) && !AllowedCategories.Contains(request.Category.Trim()))
        {
            throw new ArgumentException("Unsupported event category.");
        }

        if (!string.IsNullOrWhiteSpace(request.Format) && !string.Equals(request.Format, "JSON", StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("Only JSON export is supported for tamper-evident evidence packages.");
        }
    }

    private static void ValidateSafeText(string? value, string label, int minLength, int maxLength)
    {
        var text = value?.Trim() ?? "";
        if (text.Length < minLength) throw new ArgumentException($"{label} is required.");
        if (text.Length > maxLength) throw new ArgumentException($"{label} is too long.");
        if (text.Length > 0 && !SafeText.IsMatch(text)) throw new ArgumentException($"{label} contains unsupported characters.");
    }

    private static AuditExportFilterDto Normalize(AuditExportRequest request)
    {
        return new AuditExportFilterDto(
            string.IsNullOrWhiteSpace(request.Purpose) ? "Audit evidence export" : request.Purpose.Trim(),
            string.IsNullOrWhiteSpace(request.CaseRef) ? null : request.CaseRef.Trim(),
            request.From,
            request.To,
            string.IsNullOrWhiteSpace(request.Category) ? null : request.Category.Trim(),
            string.IsNullOrWhiteSpace(request.Severity) ? null : request.Severity.Trim().ToUpperInvariant(),
            "JSON");
    }

    private static AuditExportFilterDto DeserializeFilter(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new AuditExportFilterDto("Audit evidence export", null, null, null, null, null, "JSON");
        return JsonSerializer.Deserialize<AuditExportFilterDto>(json, JsonOptions) ?? new AuditExportFilterDto("Audit evidence export", null, null, null, null, null, "JSON");
    }

    private static string EstimateSize(int records, int anchors)
    {
        var bytes = Math.Max(1024, records * 1400 + anchors * 420 + 4096);
        return bytes < 1024 * 1024 ? $"{Math.Ceiling(bytes / 1024d):N0} KB" : $"{bytes / 1024d / 1024d:N1} MB";
    }

    private static AuditExportRecordDto ToRecord(AuditExport export) => new(
        export.ExportId,
        Reference(export),
        $"AUD-0x{export.ExportedByAuditorId.ToString("N")[..4]}",
        export.Purpose,
        FormatRange(export.FirstSequenceNo, export.LastSequenceNo),
        export.EntryCount,
        export.CreatedAt,
        export.ExpiresAt,
        Status(export));

    private static AuditExportDetailDto ToDetail(AuditExport export, string? packageJson) => new(
        export.ExportId,
        Reference(export),
        $"AUD-0x{export.ExportedByAuditorId.ToString("N")[..4]}",
        export.Purpose,
        export.CaseRef,
        FormatRange(export.FirstSequenceNo, export.LastSequenceNo),
        export.EntryCount,
        export.SignatureCount,
        export.AnchorCount,
        export.CreatedAt,
        export.CompletedAt,
        export.ExpiresAt,
        Status(export),
        export.FilterHash,
        export.ExportFileHash,
        packageJson);

    private static string Status(AuditExport export)
    {
        if (export.ExportStatus == AuditExportStatus.COMPLETED && export.ExpiresAt <= DateTimeOffset.UtcNow) return "EXPIRED";
        if (export.ExportStatus == AuditExportStatus.COMPLETED) return "READY";
        return export.ExportStatus.ToString();
    }

    private static string Reference(AuditExport export) => $"EXP-{export.ExportTime:yyyyMMdd}-{export.ExportId.ToString()[..8]}";
    private static string FormatRange(long? first, long? last) => first is null || last is null ? "No records" : $"#{first}-#{last}";

    private static readonly HashSet<string> AllowedCategories = new(StringComparer.OrdinalIgnoreCase)
    {
        "Authentication",
        "Wallet Management",
        "Trusted Recipients",
        "Transaction Risk",
        "Audit Export",
        "Chain Integrity",
        "Audit Access",
        "System",
    };

    private static AuditEventType[] EventTypesForCategory(string category)
    {
        return category.Trim().ToUpperInvariant() switch
        {
            "AUTHENTICATION" => [AuditEventType.LOGIN_SUCCESS, AuditEventType.LOGIN_FAILURE, AuditEventType.ACCOUNT_LOCKOUT, AuditEventType.ACCOUNT_RECOVERY, AuditEventType.PASSWORD_CHANGED, AuditEventType.TOTP_REGENERATED, AuditEventType.SESSION_CREATED, AuditEventType.SESSION_REVOKED],
            "WALLET MANAGEMENT" => [AuditEventType.WALLET_CREATED, AuditEventType.WALLET_UPDATED, AuditEventType.WALLET_DEACTIVATED, AuditEventType.WALLET_VERIFIED],
            "TRUSTED RECIPIENTS" => [AuditEventType.TRUSTED_RECIPIENT_ADDED, AuditEventType.TRUSTED_RECIPIENT_UPDATED, AuditEventType.TRUSTED_RECIPIENT_REMOVED],
            "TRANSACTION RISK" => [AuditEventType.TRANSACTION_SUBMITTED, AuditEventType.TRANSACTION_STATUS_CHANGED, AuditEventType.RISK_EVALUATION_COMPLETED, AuditEventType.HIGH_RISK_TRANSACTION, AuditEventType.TRANSACTION_APPROVAL_ATTEMPTED, AuditEventType.TRANSACTION_APPROVED, AuditEventType.TRANSACTION_REJECTED, AuditEventType.RISK_PARAMETER_UPDATED],
            "AUDIT EXPORT" => [AuditEventType.AUDIT_EXPORT_REQUESTED, AuditEventType.AUDIT_EXPORT_COMPLETED, AuditEventType.AUDIT_EXPORT_FAILED, AuditEventType.AUDIT_EXPORT_DOWNLOADED],
            "CHAIN INTEGRITY" => [AuditEventType.AUDIT_VERIFICATION_REQUESTED, AuditEventType.AUDIT_VERIFICATION_COMPLETED, AuditEventType.AUDIT_ANCHOR_CREATED],
            "AUDIT ACCESS" => [AuditEventType.AUDIT_LOG_VIEWED],
            _ => [],
        };
    }

    private static AuditEventType[] AllCategorizedEventTypes()
    {
        return AllowedCategories
            .Where(category => !string.Equals(category, "System", StringComparison.OrdinalIgnoreCase))
            .SelectMany(EventTypesForCategory)
            .Distinct()
            .ToArray();
    }
}

public sealed record AuditExportRequest(string Purpose, string? CaseRef, DateTimeOffset? From, DateTimeOffset? To, string? Category, string? Severity, string? Format);
public sealed record AuditExportFilterDto(string Purpose, string? CaseRef, DateTimeOffset? From, DateTimeOffset? To, string? Category, string? Severity, string Format);
public sealed record AuditExportPreviewDto(int RecordCount, long? FirstSequenceNo, long? LastSequenceNo, int SignatureCount, int AnchorCount, string EstimatedFileSize, AuditExportFilterDto SelectedFilters);
public sealed record AuditExportRecordDto(Guid ExportId, string Reference, string RequestedBy, string Purpose, string DateRange, int Records, DateTimeOffset Created, DateTimeOffset? Expires, string Status);
public sealed record AuditExportDetailDto(Guid ExportId, string Reference, string RequestedBy, string Purpose, string? CaseRef, string DateRange, int Records, int SignatureCount, int AnchorCount, DateTimeOffset Created, DateTimeOffset? Completed, DateTimeOffset? Expires, string Status, string? FilterHash, string? ExportFileHash, string? PackageJson);
public sealed record AuditExportDownloadDto(string FileName, byte[] Bytes);
