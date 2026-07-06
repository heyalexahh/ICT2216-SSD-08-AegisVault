namespace AegisVault.Api.Domain.Entities.Audit;

public class AuditAnchor
{
    public Guid AnchorId { get; set; }
    public long AnchorHeight { get; set; }
    public DateTimeOffset AnchorTime { get; set; }
    public long FirstSequenceNo { get; set; }
    public long LastSequenceNo { get; set; }
    public string AuditTipHash { get; set; } = string.Empty;
    public string AnchorRootHash { get; set; } = string.Empty;
    public string AnchorHash { get; set; } = string.Empty;
    public string? PrevAnchorHash { get; set; }
    public long? PowNonce { get; set; }
    public int? DifficultyBits { get; set; }
    public Guid? StartAuditLogId { get; set; }
    public Guid? EndAuditLogId { get; set; }

    public AuditLog? StartAuditLog { get; set; }
    public AuditLog? EndAuditLog { get; set; }
    public ICollection<AuditLog> AuditLogs { get; set; } = new List<AuditLog>();
}
