using System.Text.RegularExpressions;
using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Entities.Audit;
using AegisVault.Api.Domain.Entities.App;
using AegisVault.Api.Domain.Interfaces;
using AuditEventType = AegisVault.Api.Domain.Entities.Audit.AuditEventType;
using AuditSeverity = AegisVault.Api.Domain.Entities.Audit.AuditSeverity;
using AuditTargetType = AegisVault.Api.Domain.Entities.Audit.AuditTargetType;

namespace AegisVault.Api.Domain.Controls;

public class TrustedRecipientsControl
{
    private static readonly Regex AddressPattern = new("^0x[0-9a-fA-F]{40}$", RegexOptions.Compiled);

<<<<<<< HEAD
    private readonly iTrustedRecipientMapper trustedRecipientMapper;
    private readonly AuditLogControl? auditLogControl;
    private readonly iNotificationSender notification;
    private readonly iRateLimitCountersMapper? rateLimitMapper;

    // caps how fast one user can add recipients, so a hijacked session can't bulk-add exfil addresses
    private const int MaxAddsPerMinute = 20;

    public TrustedRecipientsControl(
        iTrustedRecipientMapper trustedRecipientMapper,
        iNotificationSender notification,
        AuditLogControl? auditLogControl = null,
        iRateLimitCountersMapper? rateLimitMapper = null)
    {
        this.trustedRecipientMapper = trustedRecipientMapper;
        this.notification = notification;
        this.auditLogControl = auditLogControl;
        this.rateLimitMapper = rateLimitMapper;
=======
    private readonly ITrustedRecipientMapper trustedRecipientMapper;
    private readonly AuditLogControl? auditLogControl;

    public TrustedRecipientsControl(ITrustedRecipientMapper trustedRecipientMapper, AuditLogControl? auditLogControl = null)
    {
        this.trustedRecipientMapper = trustedRecipientMapper;
        this.auditLogControl = auditLogControl;
>>>>>>> origin/dev
    }

    public async Task<TrustedRecipientResponse> AddTrustedRecipientAsync(Guid userId, CreateTrustedRecipientRequest request, CancellationToken cancellationToken)
    {
        if (rateLimitMapper is not null)
        {
            var count = await rateLimitMapper.IncrementAndGetAsync($"recipientadd:{userId}", ScopeType.USER, ActionType.TRUSTED_RECIPIENT_ADD, 1);
            if (count > MaxAddsPerMinute)
            {
                throw new RateLimitExceededException("Too many trusted recipients added in a short time. Wait a moment and try again.");
            }
        }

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
<<<<<<< HEAD

        // FR-7.1: audit; FR-5.2/FR-5.3: notify the owner so a hijacked session adding an
        // exfil address gets noticed fast
        await auditLogControl.AppendSafeAsync(
            AuditEventType.TRUSTED_RECIPIENT_ADDED,
            AuditSeverity.MEDIUM,
=======
        await auditLogControl.AppendSafeAsync(
            AuditEventType.TRUSTED_RECIPIENT_ADDED,
            AuditSeverity.LOW,
>>>>>>> origin/dev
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
<<<<<<< HEAD
        await notification.SendInAppNotificationAsync(
            userId,
            NotificationEventType.TRUSTED_RECIPIENT_ADDED,
            "New trusted recipient added",
            $"Recipient '{recipient.RecipientLabel}' ({MaskAddress(recipient.RecipientAddress)}) was added to your trusted list.",
            cancellationToken);
        await notification.SendEmailNotificationAsync(
            userId,
            NotificationEventType.TRUSTED_RECIPIENT_ADDED,
            "AegisVault: new trusted recipient added",
            $"A new trusted recipient '{recipient.RecipientLabel}' ({MaskAddress(recipient.RecipientAddress)}) was added to your account. " +
            "If you did not do this, sign in and remove it, then change your password.",
            cancellationToken);

=======
>>>>>>> origin/dev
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
<<<<<<< HEAD

=======
>>>>>>> origin/dev
        await auditLogControl.AppendSafeAsync(
            AuditEventType.TRUSTED_RECIPIENT_UPDATED,
            AuditSeverity.LOW,
            "Trusted recipient updated.",
            userId,
            "USER",
            AuditTargetType.TRUSTED_RECIPIENT,
            recipient.TrustedRecipientId,
<<<<<<< HEAD
            null,
            cancellationToken);

=======
            new Dictionary<string, string?>
            {
                ["network"] = recipient.NetworkType.ToString(),
            },
            cancellationToken);
>>>>>>> origin/dev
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
<<<<<<< HEAD

=======
>>>>>>> origin/dev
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
<<<<<<< HEAD
                    ["recipientAddressHash"] = AuditEventSafeAppender.Sha256Hex(recipient.RecipientAddress),
                },
                cancellationToken);
            await notification.SendInAppNotificationAsync(
                userId,
                NotificationEventType.TRUSTED_RECIPIENT_REMOVED,
                "Trusted recipient removed",
                $"Recipient '{recipient.RecipientLabel}' ({MaskAddress(recipient.RecipientAddress)}) was removed from your trusted list.",
                cancellationToken);
=======
                    ["network"] = recipient.NetworkType.ToString(),
                },
                cancellationToken);
>>>>>>> origin/dev
        }

        return ToResponse(recipient);
    }

    // NFR-3.3: notifications only ever get the masked address
    private static string MaskAddress(string address) =>
        address.Length <= 10 ? address : $"{address[..6]}...{address[^4..]}";

    // "not found" for other users' recipients so ids can't be probed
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
    [System.ComponentModel.DataAnnotations.Required]
    [System.ComponentModel.DataAnnotations.StringLength(100, MinimumLength = 1)] string RecipientLabel,
    [System.ComponentModel.DataAnnotations.Required]
    [System.ComponentModel.DataAnnotations.RegularExpression("^0x[0-9a-fA-F]{40}$")] string RecipientAddress,
    NetworkType Network,
    [System.ComponentModel.DataAnnotations.StringLength(500)] string? Remarks);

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
