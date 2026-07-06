namespace AegisVault.Api.Domain.Entities.Audit;

public sealed class AuditLogReview
{
    public Guid ReviewId { get; set; }
    public Guid AuditLogId { get; set; }
    public Guid ReviewedByAuditorId { get; set; }
    public DateTimeOffset ReviewedAt { get; set; }
    public string ReviewStatus { get; set; } = "REVIEWED";
    public string? Notes { get; set; }

    public AuditLog? AuditLog { get; set; }
}
