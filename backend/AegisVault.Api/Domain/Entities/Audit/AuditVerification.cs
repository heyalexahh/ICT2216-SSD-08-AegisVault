namespace AegisVault.Api.Domain.Entities.Audit;

public class AuditVerification
{
    public Guid VerificationId { get; set; }
    public Guid StartAuditLogId { get; set; }
    public Guid EndAuditLogId { get; set; }
    public DateTimeOffset VerificationTime { get; set; }
    public Guid VerifiedByAuditorId { get; set; }
    public string? VerificationResult { get; set; }
    public int? CheckedLogCount { get; set; }
    public string? Remarks { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public AuditLog? StartAuditLog { get; set; }
    public AuditLog? EndAuditLog { get; set; }
}
