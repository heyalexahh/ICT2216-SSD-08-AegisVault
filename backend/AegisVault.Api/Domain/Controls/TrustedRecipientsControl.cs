using System.Text.RegularExpressions;
using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Entities.Audit;
using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Api.Domain.Controls;

public class TrustedRecipientsControl
{
    private static readonly Regex AddressPattern = new("^0x[0-9a-fA-F]{40}$", RegexOptions.Compiled);

    private readonly ITrustedRecipientMapper trustedRecipientMapper;
    private readonly AuditLogControl? auditLogControl;

    public TrustedRecipientsControl(ITrustedRecipientMapper trustedRecipientMapper, AuditLogControl? auditLogControl = null)
    {
        this.trustedRecipientMapper = trustedRecipientMapper;
        this.auditLogControl = auditLogControl;
    }

    public async Task<TrustedRecipientResponse> AddTrustedRecipientAsync(Guid userId, CreateTrustedRecipientRequest request, CancellationToken cancellationToken)
    {
        ValidateLabel(request.RecipientLabel);
        ValidateRecipientAddress(request.RecipientAddress);

        var now = DateTimeOffset.UtcNow;
        var recipient = new TrustedRecipient
        {
            TrustedRecipientId = Guid.NewGuid(),
            UserId = userId,
            RecipientLabel = request.RecipientLabel.Trim(),
            RecipientAddress = request.RecipientAddress.Trim(),
            NetworkType = request.Network,
            Remarks = request.Remarks,
            Status = RecipientStatus.ACTIVE,
            CreatedAt = now,
            UpdatedAt = now,
        };

        await trustedRecipientMapper.AddAsync(recipient, cancellationToken);
        await trustedRecipientMapper.SaveChangesAsync(cancellationToken);
        await auditLogControl.AppendSafeAsync(
            AuditEventType.TRUSTED_RECIPIENT_ADDED,
            AuditSeverity.LOW,
            "Trusted recipient added.",
            userId,
            "USER",
            AuditTargetType.TRUSTED_RECIPIENT,
            recipient.TrustedRecipientId,
            new Dictionary<string, string?>
            {
                ["network"] = recipient.NetworkType.ToString(),
                ["recipientAddressHash"] = AuditEventSafeAppender.Sha256Hex(recipient.RecipientAddress),
            },
            cancellationToken);
        return ToResponse(recipient);
    }

    public async Task<IReadOnlyList<TrustedRecipientResponse>> GetTrustedRecipientsAsync(Guid userId, CancellationToken cancellationToken)
    {
        var recipients = await trustedRecipientMapper.GetByUserIdAsync(userId, includeRemoved: false, cancellationToken);
        return recipients.Select(ToResponse).ToList();
    }

    public async Task<TrustedRecipientResponse> EditTrustedRecipientAsync(Guid userId, Guid trustedRecipientId, UpdateTrustedRecipientRequest request, CancellationToken cancellationToken)
    {
        ValidateLabel(request.RecipientLabel);
        var recipient = await GetOwnedOrThrowAsync(userId, trustedRecipientId, cancellationToken);

        if (recipient.Status == RecipientStatus.REMOVED)
        {
            throw new InvalidOperationException("Cannot edit a removed recipient.");
        }

        recipient.RecipientLabel = request.RecipientLabel.Trim();
        recipient.Remarks = request.Remarks;
        recipient.UpdatedAt = DateTimeOffset.UtcNow;
        await trustedRecipientMapper.SaveChangesAsync(cancellationToken);
        await auditLogControl.AppendSafeAsync(
            AuditEventType.TRUSTED_RECIPIENT_UPDATED,
            AuditSeverity.LOW,
            "Trusted recipient updated.",
            userId,
            "USER",
            AuditTargetType.TRUSTED_RECIPIENT,
            recipient.TrustedRecipientId,
            new Dictionary<string, string?>
            {
                ["network"] = recipient.NetworkType.ToString(),
            },
            cancellationToken);
        return ToResponse(recipient);
    }

    public async Task<TrustedRecipientResponse> RemoveTrustedRecipientAsync(Guid userId, Guid trustedRecipientId, CancellationToken cancellationToken)
    {
        var recipient = await GetOwnedOrThrowAsync(userId, trustedRecipientId, cancellationToken);
        if (recipient.Status != RecipientStatus.REMOVED)
        {
            var now = DateTimeOffset.UtcNow;
            recipient.Status = RecipientStatus.REMOVED;
            recipient.RemovedAt = now;
            recipient.UpdatedAt = now;
            await trustedRecipientMapper.SaveChangesAsync(cancellationToken);
            await auditLogControl.AppendSafeAsync(
                AuditEventType.TRUSTED_RECIPIENT_REMOVED,
                AuditSeverity.MEDIUM,
                "Trusted recipient removed.",
                userId,
                "USER",
                AuditTargetType.TRUSTED_RECIPIENT,
                recipient.TrustedRecipientId,
                new Dictionary<string, string?>
                {
                    ["network"] = recipient.NetworkType.ToString(),
                },
                cancellationToken);
        }

        return ToResponse(recipient);
    }

    // Loads the recipient only if it belongs to the authenticated user; otherwise "not found"
    // so a caller can't read or modify another user's recipients by id.
    private async Task<TrustedRecipient> GetOwnedOrThrowAsync(Guid userId, Guid trustedRecipientId, CancellationToken cancellationToken)
    {
        var recipient = await trustedRecipientMapper.GetByIdAsync(trustedRecipientId, cancellationToken);
        if (recipient is null || recipient.UserId != userId)
        {
            throw new KeyNotFoundException("Trusted recipient not found.");
        }

        return recipient;
    }

    private static void ValidateLabel(string label)
    {
        if (string.IsNullOrWhiteSpace(label))
        {
            throw new InvalidOperationException("Recipient label is required.");
        }
    }

    private static void ValidateRecipientAddress(string address)
    {
        if (string.IsNullOrWhiteSpace(address) || !AddressPattern.IsMatch(address.Trim()))
        {
            throw new InvalidOperationException("Recipient address must be a valid 0x-prefixed 40-character hex address.");
        }
    }

    private static TrustedRecipientResponse ToResponse(TrustedRecipient recipient)
    {
        return new TrustedRecipientResponse(
            recipient.TrustedRecipientId,
            recipient.UserId,
            recipient.RecipientLabel,
            recipient.RecipientAddress,
            recipient.NetworkType,
            recipient.Remarks,
            recipient.Status,
            recipient.CreatedAt,
            recipient.UpdatedAt,
            recipient.RemovedAt);
    }
}

public sealed record CreateTrustedRecipientRequest(
    string RecipientLabel,
    string RecipientAddress,
    NetworkType Network,
    string? Remarks);

public sealed record UpdateTrustedRecipientRequest(
    string RecipientLabel,
    string? Remarks);

public sealed record TrustedRecipientResponse(
    Guid TrustedRecipientId,
    Guid UserId,
    string RecipientLabel,
    string RecipientAddress,
    NetworkType NetworkType,
    string? Remarks,
    RecipientStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? RemovedAt);
