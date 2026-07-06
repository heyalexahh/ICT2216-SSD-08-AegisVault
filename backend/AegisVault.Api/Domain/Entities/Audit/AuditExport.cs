namespace AegisVault.Api.Domain.Entities.Audit;

public class AuditExport
{
    public Guid ExportId { get; set; }
    public Guid? StartAuditLogId { get; set; }
    public Guid? EndAuditLogId { get; set; }
    public long? FirstSequenceNo { get; set; }
    public long? LastSequenceNo { get; set; }
    public DateTimeOffset ExportTime { get; set; }
    public Guid ExportedByAuditorId { get; set; }
    public string? FilterHash { get; set; }
    public string Purpose { get; set; } = "Audit evidence export";
    public string? CaseRef { get; set; }
    public string FilterJson { get; set; } = "{}";
    public int EntryCount { get; set; }
    public int SignatureCount { get; set; }
    public int AnchorCount { get; set; }
    public string ExportFileHash { get; set; } = string.Empty;
    public string? ExportSignature { get; set; }
    public AuditExportFormat ExportFormat { get; set; }
    public AuditExportStatus ExportStatus { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public DateTimeOffset? ExpiresAt { get; set; }
    public string? FailureReason { get; set; }

    public AuditLog? StartAuditLog { get; set; }
    public AuditLog? EndAuditLog { get; set; }
}
