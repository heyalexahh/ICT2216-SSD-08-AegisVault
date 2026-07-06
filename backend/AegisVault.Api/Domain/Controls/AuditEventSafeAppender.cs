using System.Security.Cryptography;
using System.Text;
using AegisVault.Api.Domain.Entities.Audit;

namespace AegisVault.Api.Domain.Controls;

internal static class AuditEventSafeAppender
{
    public static async Task AppendSafeAsync(
        this AuditLogControl? auditLogControl,
        AuditEventType eventType,
        AuditSeverity severity,
        string summary,
        Guid actorId,
        string? actorRole,
        AuditTargetType? targetType,
        Guid? targetId,
        IReadOnlyDictionary<string, string?>? metadata,
        CancellationToken cancellationToken)
    {
        if (auditLogControl is null) return;

        try
        {
            await auditLogControl.AppendAsync(new AuditEventRequest(
                eventType,
                severity,
                summary,
                new AuditActorContext(actorId, actorRole),
                new AuditTargetContext(targetType, targetId),
                new AuditMetadataContext(null, null, null, metadata)),
                cancellationToken);
        }
        catch (Exception ex)
        {
            // the business op already went through, so don't blow it up because the audit write
            // failed - but do log it; a silently broken audit trail is the whole thing we're avoiding
            auditLogControl.NoteAppendFailure(ex);
        }
    }

    public static string Sha256Hex(string? value)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(value?.Trim() ?? string.Empty));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
