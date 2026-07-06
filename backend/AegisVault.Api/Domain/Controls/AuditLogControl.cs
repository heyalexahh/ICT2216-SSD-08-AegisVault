using AegisVault.Api.Data.Interfaces.Audit;
using AegisVault.Api.Domain.Entities.Audit;
using AegisVault.Api.Domain.Services;

namespace AegisVault.Api.Domain.Controls;

public sealed class AuditLogControl
{
    private readonly IAuditLogMapper auditLogMapper;
    private readonly IAuditHashingService hashing;
    private readonly IAuditSigningService signing;
    private readonly AuditCanonicalizer canonicalizer;

    public AuditLogControl(
        IAuditLogMapper auditLogMapper,
        IAuditHashingService hashing,
        IAuditSigningService signing,
        AuditCanonicalizer canonicalizer)
    {
        this.auditLogMapper = auditLogMapper;
        this.hashing = hashing;
        this.signing = signing;
        this.canonicalizer = canonicalizer;
    }

    public async Task<AuditLog> AppendAsync(AuditEventRequest request, CancellationToken cancellationToken)
    {
        var tip = await auditLogMapper.GetTipAsync(cancellationToken);
        var timestamp = request.Metadata.TimestampUtc ?? DateTimeOffset.UtcNow;
        var sequence = (tip?.SequenceNo ?? 0) + 1;
        var previousHash = tip?.EntryHash;
        var payloadHash = hashing.Sha256Hex(canonicalizer.Payload(request.Metadata.Metadata));
        var sourceIpHash = string.IsNullOrWhiteSpace(request.Metadata.SourceIp)
            ? null
            : hashing.Sha256Hex(request.Metadata.SourceIp.Trim());
        var userAgentHash = string.IsNullOrWhiteSpace(request.Metadata.UserAgent)
            ? null
            : hashing.Sha256Hex(request.Metadata.UserAgent.Trim());
        var entryMaterial = canonicalizer.Entry(
            sequence,
            request.Actor.ActorId,
            request.Actor.ActorRole,
            request.EventType,
            request.Severity,
            request.Target.TargetType,
            request.Target.TargetId,
            request.EventSummary,
            payloadHash,
            sourceIpHash,
            userAgentHash,
            timestamp,
            previousHash);
        var entryHash = hashing.Sha256Hex(entryMaterial);

        var auditLog = new AuditLog
        {
            AuditLogId = Guid.NewGuid(),
            SequenceNo = sequence,
            ActorId = request.Actor.ActorId,
            ActorRole = request.Actor.ActorRole,
            EventSummary = request.EventSummary,
            EventType = request.EventType,
            Severity = request.Severity,
            TargetType = request.Target.TargetType,
            TargetId = request.Target.TargetId,
            PayloadHash = payloadHash,
            PreviousHash = previousHash,
            EntryHash = entryHash,
            Ed25519Signature = signing.Sign(entryHash),
            SigningKeyId = signing.SigningKeyId,
            SourceIp = null,
            SourceIpHash = sourceIpHash,
            UserAgentHash = userAgentHash,
            TimestampUtc = timestamp,
        };

        await auditLogMapper.InsertAsync(auditLog, cancellationToken);
        return auditLog;
    }
}

public sealed record AuditEventRequest(
    AuditEventType EventType,
    AuditSeverity Severity,
    string EventSummary,
    AuditActorContext Actor,
    AuditTargetContext Target,
    AuditMetadataContext Metadata);

public sealed record AuditActorContext(Guid ActorId, string? ActorRole);

public sealed record AuditTargetContext(AuditTargetType? TargetType, Guid? TargetId);

public sealed record AuditMetadataContext(
    string? SourceIp,
    string? UserAgent,
    DateTimeOffset? TimestampUtc,
    IReadOnlyDictionary<string, string?>? Values)
{
    public IDictionary<string, string?> Metadata => Values?.ToDictionary(item => item.Key, item => item.Value, StringComparer.Ordinal) ?? new Dictionary<string, string?>(StringComparer.Ordinal);
}
