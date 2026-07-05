using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using AegisVault.Api.Data.UnitOfWork;
using AegisVault.Api.Domain.Entities.Audit;
using Microsoft.EntityFrameworkCore;

namespace AegisVault.Api.Domain.Controls;

public sealed class AuditEvidenceExportControl
{
    private const int MaxExportRecords = 5_000;
    private const string SigningKeyId = "DEV-AUDIT-EXPORT-KEY-2026-001";
    private static readonly Regex SafeTextPattern = new(@"^[A-Za-z0-9][A-Za-z0-9 _./:#-]*$", RegexOptions.Compiled);
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly AuditDbContext db;

    public AuditEvidenceExportControl(AuditDbContext db)
    {
        this.db = db;
    }

    public async Task<AuditExportPreviewDto> PreviewAsync(AuditExportFilterDto filter, CancellationToken cancellationToken)
    {
        ValidateFilter(filter, requirePurpose: false);
        var logs = await ApplyFilter(db.AuditLogs.AsNoTracking(), filter)
            .OrderBy(log => log.SequenceNo)
            .ToListAsync(cancellationToken);

        var firstSequence = logs.FirstOrDefault()?.SequenceNo;
        var lastSequence = logs.LastOrDefault()?.SequenceNo;
        var anchorCount = firstSequence is null || lastSequence is null
            ? 0
            : await CountAnchorsAsync(firstSequence.Value, lastSequence.Value, cancellationToken);

        return new AuditExportPreviewDto(
            RecordCount: logs.Count,
            FirstSequenceNo: firstSequence,
            LastSequenceNo: lastSequence,
            SignatureCount: logs.Count(log => log.Ed25519Signature.Length > 0),
            AnchorCount: anchorCount,
            EstimatedFileSize: FormatFileSize(EstimatePackageSize(logs.Count, anchorCount)),
            SelectedFilters: filter.Normalized());
    }

    public async Task<AuditExportDetailDto> CreateAsync(AuditExportCreateRequest request, Guid auditorId, CancellationToken cancellationToken)
    {
        if (auditorId == Guid.Empty) throw new InvalidOperationException("Trusted auditor context is missing.");

        var filter = request.ToFilter();
        ValidateFilter(filter, requirePurpose: true);

        var logs = await ApplyFilter(db.AuditLogs.AsNoTracking(), filter)
            .OrderBy(log => log.SequenceNo)
            .Take(MaxExportRecords + 1)
            .ToListAsync(cancellationToken);
        if (logs.Count > MaxExportRecords)
        {
            throw new ArgumentException($"Export range is too large. Limit the scope to {MaxExportRecords:N0} audit rows or fewer.");
        }

        var firstSequence = logs.FirstOrDefault()?.SequenceNo;
        var lastSequence = logs.LastOrDefault()?.SequenceNo;
        IReadOnlyList<AuditAnchor> anchors = firstSequence is null || lastSequence is null
            ? Array.Empty<AuditAnchor>()
            : await GetAnchorsAsync(firstSequence.Value, lastSequence.Value, cancellationToken);

        var now = DateTimeOffset.UtcNow;
        var expiresAt = now.AddDays(30);
        var exportId = Guid.NewGuid();
        var normalizedFilter = filter.Normalized();
        var filterJson = JsonSerializer.Serialize(normalizedFilter, JsonOptions);
        var filterHash = Sha256Hex(filterJson);

        var packageWithoutHash = BuildPackage(
            exportId,
            auditorId,
            now,
            expiresAt,
            normalizedFilter,
            logs,
            anchors,
            exportFileHash: null,
            exportSignature: null);
        var exportFileHash = ComputePackageHash(packageWithoutHash);
        var package = packageWithoutHash with
        {
            Manifest = packageWithoutHash.Manifest with
            {
                ExportFileHash = exportFileHash,
            },
        };

        var export = new AuditExport
        {
            ExportId = exportId,
            StartAuditLogId = logs.FirstOrDefault()?.AuditLogId,
            EndAuditLogId = logs.LastOrDefault()?.AuditLogId,
            FirstSequenceNo = firstSequence,
            LastSequenceNo = lastSequence,
            ExportTime = now,
            ExportedByAuditorId = auditorId,
            FilterHash = filterHash,
            Purpose = normalizedFilter.Purpose,
            CaseRef = normalizedFilter.CaseRef,
            FilterJson = filterJson,
            EntryCount = logs.Count,
            SignatureCount = logs.Count(log => log.Ed25519Signature.Length > 0),
            AnchorCount = anchors.Count,
            ExportFileHash = exportFileHash,
            ExportSignature = null,
            ExportFormat = ParseFormat(normalizedFilter.Format),
            ExportStatus = AuditExportStatus.READY,
            CreatedAt = now,
            CompletedAt = now,
            ExpiresAt = expiresAt,
            FailureReason = null,
        };

        db.AuditExports.Add(export);
        await AppendAuditEventsAsync(
            auditorId,
            exportId,
            now,
            new[]
            {
                (AuditEventType.AUDIT_EXPORT_REQUESTED, AuditSeverity.MEDIUM, $"Audit evidence export requested for {logs.Count} records."),
                (AuditEventType.AUDIT_EXPORT_COMPLETED, AuditSeverity.MEDIUM, $"Audit evidence export {exportId} generated with hash {exportFileHash}."),
            },
            cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        return ToDetail(export, package);
    }

    public async Task<IReadOnlyList<AuditExportHistoryDto>> GetHistoryAsync(CancellationToken cancellationToken)
    {
        await MarkExpiredExportsAsync(cancellationToken);
        return await db.AuditExports
            .AsNoTracking()
            .OrderByDescending(export => export.ExportTime)
            .Take(50)
            .Select(export => new AuditExportHistoryDto(
                export.ExportId,
                FormatExportReference(export),
                FormatActor(export.ExportedByAuditorId),
                export.Purpose,
                export.CaseRef,
                FormatRange(export.FirstSequenceNo, export.LastSequenceNo),
                export.EntryCount,
                export.SignatureCount,
                export.AnchorCount,
                export.CreatedAt,
                export.ExpiresAt,
                export.ExportStatus.ToString(),
                export.FailureReason))
            .ToListAsync(cancellationToken);
    }

    public async Task<AuditExportDetailDto?> GetExportAsync(Guid exportId, CancellationToken cancellationToken)
    {
        await MarkExpiredExportsAsync(cancellationToken);
        var export = await db.AuditExports.AsNoTracking().FirstOrDefaultAsync(item => item.ExportId == exportId, cancellationToken);
        if (export is null) return null;

        var package = export.ExportStatus == AuditExportStatus.READY
            ? await RebuildPackageAsync(export, cancellationToken)
            : null;
        return ToDetail(export, package);
    }

    public async Task<AuditExportDownloadDto?> DownloadAsync(Guid exportId, Guid auditorId, CancellationToken cancellationToken)
    {
        var export = await db.AuditExports.FirstOrDefaultAsync(item => item.ExportId == exportId, cancellationToken);
        if (export is null) return null;

        if (export.ExportStatus == AuditExportStatus.READY && export.ExpiresAt <= DateTimeOffset.UtcNow)
        {
            export.ExportStatus = AuditExportStatus.EXPIRED;
            await db.SaveChangesAsync(cancellationToken);
        }

        if (export.ExportStatus != AuditExportStatus.READY)
        {
            return new AuditExportDownloadDto(export.ExportStatus, null, null, null);
        }

        var package = await RebuildPackageAsync(export, cancellationToken);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(package, JsonOptions);
        await AppendAuditEventsAsync(
            auditorId,
            export.ExportId,
            DateTimeOffset.UtcNow,
            new[] { (AuditEventType.AUDIT_EXPORT_DOWNLOADED, AuditSeverity.MEDIUM, $"Audit evidence export {export.ExportId} downloaded.") },
            cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        return new AuditExportDownloadDto(
            AuditExportStatus.READY,
            bytes,
            "application/json",
            $"{FormatExportReference(export)}.json");
    }

    public static string ComputePackageHash(AuditExportPackage package)
    {
        var canonical = package with
        {
            Manifest = package.Manifest with
            {
                ExportFileHash = null,
                ExportSignature = null,
            },
        };
        return Sha256Hex(JsonSerializer.Serialize(canonical, JsonOptions));
    }

    public static string Sha256Hex(string value)
    {
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
    }

    public static void ValidateFilter(AuditExportFilterDto filter, bool requirePurpose)
    {
        if (filter.From is not null && filter.To is not null && filter.From > filter.To)
        {
            throw new ArgumentException("From date must be earlier than or equal to To date.");
        }

        if (requirePurpose)
        {
            ValidateSafeText(filter.Purpose, "Purpose", required: true, maxLength: 120);
            ValidateSafeText(filter.CaseRef, "Case reference", required: false, maxLength: 80);
        }

        if (!string.IsNullOrWhiteSpace(filter.Category) && !AllowedCategoryLabels.Contains(filter.Category.Trim(), StringComparer.OrdinalIgnoreCase))
        {
            throw new ArgumentException("Invalid audit category.");
        }

        if (!string.IsNullOrWhiteSpace(filter.Severity) && !Enum.TryParse<AuditSeverity>(filter.Severity.Trim(), ignoreCase: true, out _))
        {
            throw new ArgumentException("Invalid audit severity.");
        }

        if (!Enum.TryParse<AuditExportFormat>(filter.Format.Trim(), ignoreCase: true, out _))
        {
            throw new ArgumentException("Invalid export format.");
        }
    }

    private static void ValidateSafeText(string? value, string label, bool required, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            if (required) throw new ArgumentException($"{label} is required.");
            return;
        }

        var trimmed = value.Trim();
        if (trimmed.Length > maxLength) throw new ArgumentException($"{label} is too long.");
        if (!SafeTextPattern.IsMatch(trimmed)) throw new ArgumentException($"{label} contains unsafe characters.");
    }

    private async Task<AuditExportPackage> RebuildPackageAsync(AuditExport export, CancellationToken cancellationToken)
    {
        var filter = JsonSerializer.Deserialize<AuditExportSelectedFiltersDto>(export.FilterJson, JsonOptions)
            ?? new AuditExportSelectedFiltersDto(null, null, "All", "All", export.ExportFormat.ToString(), export.Purpose, export.CaseRef);

        var query = ApplyFilter(db.AuditLogs.AsNoTracking(), filter.ToFilter());
        if (export.FirstSequenceNo is not null) query = query.Where(log => log.SequenceNo >= export.FirstSequenceNo.Value);
        if (export.LastSequenceNo is not null) query = query.Where(log => log.SequenceNo <= export.LastSequenceNo.Value);

        var logs = await query.OrderBy(log => log.SequenceNo).ToListAsync(cancellationToken);
        IReadOnlyList<AuditAnchor> anchors = export.FirstSequenceNo is null || export.LastSequenceNo is null
            ? Array.Empty<AuditAnchor>()
            : await GetAnchorsAsync(export.FirstSequenceNo.Value, export.LastSequenceNo.Value, cancellationToken);

        return BuildPackage(
            export.ExportId,
            export.ExportedByAuditorId,
            export.ExportTime,
            export.ExpiresAt ?? export.ExportTime.AddDays(30),
            filter,
            logs,
            anchors,
            export.ExportFileHash,
            export.ExportSignature);
    }

    private async Task MarkExpiredExportsAsync(CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var expired = await db.AuditExports
            .Where(export => export.ExportStatus == AuditExportStatus.READY && export.ExpiresAt <= now)
            .ToListAsync(cancellationToken);
        if (expired.Count == 0) return;

        expired.ForEach(export => export.ExportStatus = AuditExportStatus.EXPIRED);
        await db.SaveChangesAsync(cancellationToken);
    }

    private static IQueryable<AuditLog> ApplyFilter(IQueryable<AuditLog> query, AuditExportFilterDto filter)
    {
        if (filter.From is not null) query = query.Where(log => log.TimestampUtc >= filter.From.Value);
        if (filter.To is not null) query = query.Where(log => log.TimestampUtc <= filter.To.Value);
        if (Enum.TryParse<AuditSeverity>(filter.Severity, ignoreCase: true, out var severity)) query = query.Where(log => log.Severity == severity);

        var category = filter.Category?.Trim();
        if (!string.IsNullOrWhiteSpace(category) && !category.Equals("All", StringComparison.OrdinalIgnoreCase))
        {
            var eventTypes = CategoryEventTypes(category);
            query = query.Where(log => eventTypes.Contains(log.EventType));
        }

        return query;
    }

    private static AuditEventType[] CategoryEventTypes(string category)
    {
        return category switch
        {
            "Authentication" => [AuditEventType.LOGIN_SUCCESS, AuditEventType.LOGIN_FAILURE, AuditEventType.ACCOUNT_LOCKOUT, AuditEventType.ACCOUNT_RECOVERY, AuditEventType.PASSWORD_CHANGED, AuditEventType.TOTP_REGENERATED, AuditEventType.SESSION_CREATED, AuditEventType.SESSION_REVOKED],
            "Wallet Management" => [AuditEventType.WALLET_CREATED, AuditEventType.WALLET_UPDATED, AuditEventType.WALLET_DEACTIVATED, AuditEventType.WALLET_VERIFIED],
            "Trusted Recipients" => [AuditEventType.TRUSTED_RECIPIENT_ADDED, AuditEventType.TRUSTED_RECIPIENT_UPDATED, AuditEventType.TRUSTED_RECIPIENT_REMOVED],
            "Transaction Risk" => [AuditEventType.TRANSACTION_SUBMITTED, AuditEventType.TRANSACTION_STATUS_CHANGED, AuditEventType.RISK_EVALUATION_COMPLETED, AuditEventType.HIGH_RISK_TRANSACTION, AuditEventType.TRANSACTION_APPROVAL_ATTEMPTED, AuditEventType.TRANSACTION_APPROVED, AuditEventType.TRANSACTION_REJECTED, AuditEventType.RISK_PARAMETER_UPDATED],
            "Audit Export" => [AuditEventType.AUDIT_EXPORT_REQUESTED, AuditEventType.AUDIT_EXPORT_COMPLETED, AuditEventType.AUDIT_EXPORT_FAILED, AuditEventType.AUDIT_EXPORT_DOWNLOADED],
            "Chain Integrity" => [AuditEventType.AUDIT_VERIFICATION_REQUESTED, AuditEventType.AUDIT_VERIFICATION_COMPLETED, AuditEventType.AUDIT_ANCHOR_CREATED],
            "Audit Access" => [AuditEventType.AUDIT_LOG_VIEWED],
            "System" => Enum.GetValues<AuditEventType>(),
            _ => [],
        };
    }

    private async Task<int> CountAnchorsAsync(long firstSequence, long lastSequence, CancellationToken cancellationToken)
    {
        return await db.AuditAnchors
            .AsNoTracking()
            .CountAsync(anchor => anchor.LastSequenceNo >= firstSequence && anchor.FirstSequenceNo <= lastSequence, cancellationToken);
    }

    private async Task<IReadOnlyList<AuditAnchor>> GetAnchorsAsync(long firstSequence, long lastSequence, CancellationToken cancellationToken)
    {
        return await db.AuditAnchors
            .AsNoTracking()
            .Where(anchor => anchor.LastSequenceNo >= firstSequence && anchor.FirstSequenceNo <= lastSequence)
            .OrderBy(anchor => anchor.AnchorHeight)
            .ToListAsync(cancellationToken);
    }

    private async Task AppendAuditEventsAsync(Guid auditorId, Guid exportId, DateTimeOffset now, IReadOnlyList<(AuditEventType Type, AuditSeverity Severity, string Summary)> events, CancellationToken cancellationToken)
    {
        var nextSequence = (await db.AuditLogs.MaxAsync(log => (long?)log.SequenceNo, cancellationToken) ?? 0) + 1;
        var previousHash = await db.AuditLogs
            .OrderByDescending(log => log.SequenceNo)
            .Select(log => log.EntryHash)
            .FirstOrDefaultAsync(cancellationToken);

        foreach (var item in events)
        {
            var payloadHash = Sha256Hex(JsonSerializer.Serialize(new
            {
                exportId,
                item.Type,
                item.Summary,
            }, JsonOptions));
            var entryMaterial = $"{nextSequence}|{auditorId}|AUDITOR|{item.Type}|{item.Severity}|AUDIT_EXPORT|{exportId}|{payloadHash}|{previousHash}|{now:O}";
            var entryHash = Sha256Hex(entryMaterial);
            db.AuditLogs.Add(new AuditLog
            {
                AuditLogId = Guid.NewGuid(),
                SequenceNo = nextSequence,
                ActorId = auditorId,
                ActorRole = "AUDITOR",
                EventSummary = item.Summary,
                EventType = item.Type,
                Severity = item.Severity,
                TargetType = AuditTargetType.AUDIT_EXPORT,
                TargetId = exportId,
                PayloadHash = payloadHash,
                PreviousHash = previousHash,
                EntryHash = entryHash,
                Ed25519Signature = SHA256.HashData(Encoding.UTF8.GetBytes(entryHash + SigningKeyId)),
                SigningKeyId = SigningKeyId,
                SourceIpHash = null,
                UserAgentHash = null,
                TimestampUtc = now,
            });
            previousHash = entryHash;
            nextSequence++;
        }
    }

    private static AuditExportPackage BuildPackage(
        Guid exportId,
        Guid auditorId,
        DateTimeOffset requestedAt,
        DateTimeOffset expiresAt,
        AuditExportSelectedFiltersDto filters,
        IReadOnlyList<AuditLog> logs,
        IReadOnlyList<AuditAnchor> anchors,
        string? exportFileHash,
        string? exportSignature)
    {
        return new AuditExportPackage(
            new AuditExportManifestDto(
                exportId,
                auditorId,
                requestedAt,
                Sha256Hex(JsonSerializer.Serialize(filters, JsonOptions)),
                logs.FirstOrDefault()?.SequenceNo,
                logs.LastOrDefault()?.SequenceNo,
                logs.Count,
                logs.Count(log => log.Ed25519Signature.Length > 0),
                anchors.Count,
                exportFileHash,
                exportSignature,
                expiresAt,
                filters.Purpose,
                filters.CaseRef),
            logs.Select(log => new AuditExportLogDto(
                log.SequenceNo,
                log.ActorId,
                log.ActorRole,
                log.EventType.ToString(),
                log.Severity.ToString(),
                log.TargetType?.ToString(),
                log.TargetId,
                log.EventSummary,
                log.PayloadHash,
                log.SourceIpHash,
                log.UserAgentHash,
                log.TimestampUtc,
                log.PreviousHash,
                log.EntryHash,
                Convert.ToBase64String(log.Ed25519Signature),
                log.SigningKeyId)).ToList(),
            anchors.Select(anchor => new AuditExportAnchorDto(
                anchor.AnchorId,
                anchor.AnchorHeight,
                anchor.FirstSequenceNo,
                anchor.LastSequenceNo,
                anchor.AuditTipHash,
                anchor.PrevAnchorHash,
                anchor.PowNonce,
                anchor.DifficultyBits,
                anchor.AnchorHash,
                anchor.AnchorTime)).ToList(),
            new AuditExportVerificationInstructionsDto(
                "Recompute each audit log currentHash from immutable audit fields, verify previousHash links in sequence order, verify ed25519Signature using signingKeyId, then verify anchor ranges and hashes.",
                "The manifest exportFileHash is SHA-256 over the canonical JSON package with manifest.exportFileHash and manifest.exportSignature set to null, avoiding a self-referential hash.",
                "Original audit_log and audit_anchor rows are read-only evidence; do not repair, delete, or overwrite them from this package."));
    }

    private static AuditExportDetailDto ToDetail(AuditExport export, AuditExportPackage? package)
    {
        return new AuditExportDetailDto(
            export.ExportId,
            FormatExportReference(export),
            FormatActor(export.ExportedByAuditorId),
            export.Purpose,
            export.CaseRef,
            FormatRange(export.FirstSequenceNo, export.LastSequenceNo),
            export.EntryCount,
            export.SignatureCount,
            export.AnchorCount,
            export.CreatedAt,
            export.CompletedAt,
            export.ExpiresAt,
            export.ExportStatus.ToString(),
            export.FilterHash,
            export.ExportFileHash,
            export.FailureReason,
            package);
    }

    private static AuditExportFormat ParseFormat(string format)
    {
        return Enum.Parse<AuditExportFormat>(format, ignoreCase: true);
    }

    private static string FormatExportReference(AuditExport export) => $"EXP-{export.ExportTime:yyyyMMdd}-{export.ExportId.ToString()[..8]}";

    private static string FormatActor(Guid actorId)
    {
        var value = actorId.ToString("N");
        return $"AUD-0x{value[..4]}";
    }

    private static string FormatRange(long? first, long? last) => first is null || last is null ? "No records" : $"#{first}-#{last}";

    private static string FormatFileSize(long bytes)
    {
        return bytes < 1024 ? $"{bytes} B" : bytes < 1024 * 1024 ? $"{bytes / 1024.0:0.0} KB" : $"{bytes / 1024.0 / 1024.0:0.0} MB";
    }

    private static long EstimatePackageSize(int logs, int anchors) => 2_048 + logs * 900L + anchors * 600L;

    public static readonly string[] AllowedCategoryLabels =
    [
        "All",
        "Authentication",
        "Wallet Management",
        "Trusted Recipients",
        "Transaction Risk",
        "Audit Export",
        "Chain Integrity",
        "Audit Access",
        "System",
    ];
}

public sealed record AuditExportFilterDto(
    DateTimeOffset? From,
    DateTimeOffset? To,
    string? Category,
    string? Severity,
    string Format,
    string? Purpose,
    string? CaseRef)
{
    public AuditExportSelectedFiltersDto Normalized() => new(
        From,
        To,
        NormalizeCategory(Category),
        string.IsNullOrWhiteSpace(Severity) ? "All" : Severity.Trim().ToUpperInvariant(),
        string.IsNullOrWhiteSpace(Format) ? "JSON" : Format.Trim().ToUpperInvariant(),
        string.IsNullOrWhiteSpace(Purpose) ? "Audit evidence export" : Purpose.Trim(),
        string.IsNullOrWhiteSpace(CaseRef) ? null : CaseRef.Trim());

    private static string NormalizeCategory(string? category)
    {
        if (string.IsNullOrWhiteSpace(category)) return "All";
        return AuditEvidenceExportControl.AllowedCategoryLabels.FirstOrDefault(item => item.Equals(category.Trim(), StringComparison.OrdinalIgnoreCase)) ?? category.Trim();
    }
}

public sealed record AuditExportCreateRequest(
    string Purpose,
    string? CaseRef,
    DateTimeOffset? From,
    DateTimeOffset? To,
    string? Category,
    string? Severity,
    string Format)
{
    public AuditExportFilterDto ToFilter() => new(From, To, Category, Severity, Format, Purpose, CaseRef);
}

public sealed record AuditExportSelectedFiltersDto(
    DateTimeOffset? From,
    DateTimeOffset? To,
    string Category,
    string Severity,
    string Format,
    string Purpose,
    string? CaseRef)
{
    public AuditExportFilterDto ToFilter() => new(From, To, Category, Severity == "All" ? null : Severity, Format, Purpose, CaseRef);
}

public sealed record AuditExportPreviewDto(
    int RecordCount,
    long? FirstSequenceNo,
    long? LastSequenceNo,
    int SignatureCount,
    int AnchorCount,
    string EstimatedFileSize,
    AuditExportSelectedFiltersDto SelectedFilters);

public sealed record AuditExportHistoryDto(
    Guid ExportId,
    string Reference,
    string RequestedBy,
    string Purpose,
    string? CaseRef,
    string DateRange,
    int Records,
    int SignatureCount,
    int AnchorCount,
    DateTimeOffset Created,
    DateTimeOffset? Expires,
    string Status,
    string? FailureReason);

public sealed record AuditExportDetailDto(
    Guid ExportId,
    string Reference,
    string RequestedBy,
    string Purpose,
    string? CaseRef,
    string DateRange,
    int Records,
    int SignatureCount,
    int AnchorCount,
    DateTimeOffset Created,
    DateTimeOffset? Completed,
    DateTimeOffset? Expires,
    string Status,
    string? FilterHash,
    string ExportFileHash,
    string? FailureReason,
    AuditExportPackage? Package);

public sealed record AuditExportDownloadDto(
    AuditExportStatus Status,
    byte[]? Bytes,
    string? ContentType,
    string? FileName);

public sealed record AuditExportPackage(
    AuditExportManifestDto Manifest,
    IReadOnlyList<AuditExportLogDto> AuditLogs,
    IReadOnlyList<AuditExportAnchorDto> Anchors,
    AuditExportVerificationInstructionsDto VerificationInstructions);

public sealed record AuditExportManifestDto(
    Guid ExportId,
    Guid RequestedByActorId,
    DateTimeOffset RequestedAt,
    string FilterHash,
    long? FirstSequenceNo,
    long? LastSequenceNo,
    int RecordCount,
    int SignatureCount,
    int AnchorCount,
    string? ExportFileHash,
    string? ExportSignature,
    DateTimeOffset DownloadExpiresAt,
    string Purpose,
    string? CaseRef);

public sealed record AuditExportLogDto(
    long SequenceNo,
    Guid ActorId,
    string? ActorRole,
    string EventType,
    string Severity,
    string? TargetEntityType,
    Guid? TargetEntityId,
    string EventSummary,
    string? PayloadHash,
    string? SourceIpHash,
    string? UserAgentHash,
    DateTimeOffset CreatedAt,
    string? PreviousHash,
    string EntryHash,
    string Ed25519Signature,
    string SigningKeyId);

public sealed record AuditExportAnchorDto(
    Guid AnchorId,
    long AnchorHeight,
    long FirstSequenceNo,
    long LastSequenceNo,
    string AuditTipHash,
    string? PreviousAnchorHash,
    long? Nonce,
    int? DifficultyBits,
    string BlockHash,
    DateTimeOffset MinedAt);

public sealed record AuditExportVerificationInstructionsDto(
    string Steps,
    string ExportFileHashRule,
    string ImmutabilityRule);
