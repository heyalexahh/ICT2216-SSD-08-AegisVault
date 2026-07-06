using System.Text.Json;
using AegisVault.Api.Domain.Entities.Audit;

namespace AegisVault.Api.Domain.Services;

public sealed class AuditCanonicalizer
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = false,
    };

    public string Payload(IDictionary<string, string?> metadata)
    {
        var sorted = metadata
            .Where(item => !string.IsNullOrWhiteSpace(item.Value))
            .OrderBy(item => item.Key, StringComparer.Ordinal)
            .ToDictionary(item => item.Key, item => item.Value, StringComparer.Ordinal);
        return "audit-payload-v1|" + JsonSerializer.Serialize(sorted, JsonOptions);
    }

    public string Entry(
        long sequenceNo,
        Guid actorId,
        string? actorRole,
        AuditEventType eventType,
        AuditSeverity severity,
        AuditTargetType? targetType,
        Guid? targetId,
        string eventSummary,
        string? payloadHash,
        string? sourceIpHash,
        string? userAgentHash,
        DateTimeOffset timestamp,
        string? previousHash)
    {
        return string.Join('|', new[]
        {
            "audit-entry-v1",
            sequenceNo.ToString(),
            actorId.ToString("D"),
            actorRole ?? "",
            eventType.ToString(),
            severity.ToString(),
            targetType?.ToString() ?? "",
            targetId?.ToString("D") ?? "",
            eventSummary,
            payloadHash ?? "",
            sourceIpHash ?? "",
            userAgentHash ?? "",
            timestamp.ToUniversalTime().ToString("O"),
            previousHash ?? "",
        });
    }
}
