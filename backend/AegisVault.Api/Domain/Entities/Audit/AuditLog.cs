using System.Net;

namespace AegisVault.Api.Domain.Entities.Audit;

public class AuditLog
{
    public Guid AuditLogId { get; set; }
    public long SequenceNo { get; set; }
    public Guid? AnchorId { get; set; }
    public Guid ActorId { get; set; }
    public string? ActorRole { get; set; }
    public string EventSummary { get; set; } = string.Empty;
    public AuditEventType EventType { get; set; }
    public AuditSeverity Severity { get; set; }
    public AuditTargetType? TargetType { get; set; }
    public Guid? TargetId { get; set; }
    public string? PayloadHash { get; set; }
    public string EntryHash { get; set; } = string.Empty;
    public string? PreviousHash { get; set; }
    public byte[] Ed25519Signature { get; set; } = [];
    public string SigningKeyId { get; set; } = string.Empty;
    public IPAddress? SourceIp { get; set; }
    public string? SourceIpHash { get; set; }
    public string? UserAgentHash { get; set; }
    public DateTimeOffset TimestampUtc { get; set; }

    public AuditAnchor? Anchor { get; set; }
}
