namespace AegisVault.Api.Domain.Entities.Audit;

public class AuditVerification
{
    public Guid VerificationId { get; set; }
    public Guid? StartAuditLogId { get; set; }
    public Guid? EndAuditLogId { get; set; }
    public long? FirstSequenceNo { get; set; }
    public long? LastSequenceNo { get; set; }
    public DateTimeOffset VerificationTime { get; set; }
    public Guid VerifiedByAuditorId { get; set; }
    public AuditVerificationResult VerificationResult { get; set; }
    public int? CheckedLogCount { get; set; }
    public long? FailedSequenceNo { get; set; }
    public string? ReportHash { get; set; }
    public string? Remarks { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }

    public AuditLog? StartAuditLog { get; set; }
    public AuditLog? EndAuditLog { get; set; }
}
