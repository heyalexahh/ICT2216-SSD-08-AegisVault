using System.Net;

namespace AegisVault.Api.Domain.Entities.Audit;

public class AuditLog
{
    public Guid AuditLogId { get; set; }
    public Guid AnchorId { get; set; }
    public Guid ActorId { get; set; }
    public string? ActorRole { get; set; }
    public string? EventDescription { get; set; }
    public AuditEventType EventType { get; set; }
    public AuditSeverity Severity { get; set; }
    public AuditTargetType? TargetType { get; set; }
    public Guid? TargetId { get; set; }
    public string CurrentHash { get; set; } = string.Empty;
    public string? PreviousHash { get; set; }
    public byte[] Ed25519Signature { get; set; } = [];
    public IPAddress? SourceIp { get; set; }
    public DateTimeOffset Timestamp { get; set; }

    public AuditAnchor? Anchor { get; set; }
}
