using AegisVault.Api.Data.Interfaces.Audit;
using AegisVault.Api.Domain.Entities.Audit;
using AegisVault.Api.Domain.Services;
using System.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace AegisVault.Api.Domain.Controls;

public sealed class AuditLogControl
{
    private readonly iAuditLogMapper auditLogMapper;
    private readonly iAuditHashingService hashing;
    private readonly iAuditSigningService signing;
    private readonly AuditCanonicalizer canonicalizer;
    private readonly ILogger<AuditLogControl> logger;
    private readonly IHttpContextAccessor httpContextAccessor;

    public AuditLogControl(
        iAuditLogMapper auditLogMapper,
        iAuditHashingService hashing,
        iAuditSigningService signing,
        AuditCanonicalizer canonicalizer,
        ILogger<AuditLogControl>? logger = null,
        IHttpContextAccessor? httpContextAccessor = null)
    {
        this.auditLogMapper = auditLogMapper;
        this.hashing = hashing;
        this.signing = signing;
        this.canonicalizer = canonicalizer;
        this.logger = logger ?? NullLogger<AuditLogControl>.Instance;
        this.httpContextAccessor = httpContextAccessor;
    }

    // AppendSafeAsync calls this from its catch so a failed audit write gets logged instead of
    // just disappearing.
    internal void NoteAppendFailure(Exception ex) =>
        logger.LogError(ex, "Audit append failed; a security event may be unrecorded.");

    public async Task<AuditLog> AppendAsync(AuditEventRequest request, CancellationToken cancellationToken)
    {
        return await auditLogMapper.AppendWithLockAsync(tip =>
        {
        // postgres only stores microseconds, so truncate before hashing or verification
        // breaks after a round-trip
        var rawTimestamp = request.Metadata.TimestampUtc ?? DateTimeOffset.UtcNow;
        var timestamp = new DateTimeOffset(rawTimestamp.Ticks - (rawTimestamp.Ticks % 10), rawTimestamp.Offset);
        var sequence = (tip?.SequenceNo ?? 0) + 1;
        var previousHash = tip?.EntryHash;
        var payloadHash = hashing.Sha256Hex(canonicalizer.Payload(request.Metadata.Metadata));
        // FSR-6.2: most call sites don't thread the request context through, so fall back to
        // the current HTTP request. background services have no HttpContext and stay null.
        var httpContext = httpContextAccessor?.HttpContext;
        var sourceIp = string.IsNullOrWhiteSpace(request.Metadata.SourceIp)
            ? httpContext?.Connection.RemoteIpAddress?.ToString()
            : request.Metadata.SourceIp;
        var userAgent = string.IsNullOrWhiteSpace(request.Metadata.UserAgent)
            ? httpContext?.Request.Headers.UserAgent.ToString()
            : request.Metadata.UserAgent;
        var sourceIpHash = string.IsNullOrWhiteSpace(sourceIp)
            ? null
            : hashing.Sha256Hex(sourceIp.Trim());
        var userAgentHash = string.IsNullOrWhiteSpace(userAgent)
            ? null
            : hashing.Sha256Hex(userAgent.Trim());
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

        return new AuditLog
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
                        SourceIp = string.IsNullOrWhiteSpace(sourceIp)
                ? null
                : IPAddress.TryParse(sourceIp.Trim(), out var parsedIp) ? parsedIp : null,
            SourceIpHash = sourceIpHash,
            UserAgentHash = userAgentHash,
            TimestampUtc = timestamp,
        };
        }, cancellationToken);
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
