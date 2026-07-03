using System.Text.RegularExpressions;
using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Api.Domain.Controls;

public class TrustedRecipientsControl
{
    private static readonly Guid DevUserId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid DevAdminUserId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid DevAuditorUserId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly Regex AddressPattern = new("^0x[0-9a-fA-F]{40}$", RegexOptions.Compiled);

    private readonly ITrustedRecipientMapper trustedRecipientMapper;

    public TrustedRecipientsControl(ITrustedRecipientMapper trustedRecipientMapper)
    {
        this.trustedRecipientMapper = trustedRecipientMapper;
    }

    public async Task<TrustedRecipientResponse> AddTrustedRecipientAsync(CreateTrustedRecipientRequest request, CancellationToken cancellationToken)
    {
        ValidateLabel(request.RecipientLabel);
        ValidateRecipientAddress(request.RecipientAddress);
        await EnsureUserExistsAsync(request.UserId, cancellationToken);

        var now = DateTimeOffset.UtcNow;
        var recipient = new TrustedRecipient
        {
            TrustedRecipientId = Guid.NewGuid(),
            UserId = request.UserId,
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
        return ToResponse(recipient);
    }

    public async Task<IReadOnlyList<TrustedRecipientResponse>> GetTrustedRecipientsAsync(Guid userId, CancellationToken cancellationToken)
    {
        var recipients = await trustedRecipientMapper.GetByUserIdAsync(userId, includeRemoved: false, cancellationToken);
        return recipients.Select(ToResponse).ToList();
    }

    public async Task<TrustedRecipientResponse> EditTrustedRecipientAsync(Guid trustedRecipientId, UpdateTrustedRecipientRequest request, CancellationToken cancellationToken)
    {
        ValidateLabel(request.RecipientLabel);
        var recipient = await GetTrackedOrThrowAsync(trustedRecipientId, cancellationToken);

        if (recipient.Status == RecipientStatus.REMOVED)
        {
            throw new InvalidOperationException("Cannot edit a removed recipient.");
        }

        recipient.RecipientLabel = request.RecipientLabel.Trim();
        recipient.Remarks = request.Remarks;
        recipient.UpdatedAt = DateTimeOffset.UtcNow;
        await trustedRecipientMapper.SaveChangesAsync(cancellationToken);
        return ToResponse(recipient);
    }

    public async Task<TrustedRecipientResponse> RemoveTrustedRecipientAsync(Guid trustedRecipientId, CancellationToken cancellationToken)
    {
        var recipient = await GetTrackedOrThrowAsync(trustedRecipientId, cancellationToken);
        if (recipient.Status != RecipientStatus.REMOVED)
        {
            var now = DateTimeOffset.UtcNow;
            recipient.Status = RecipientStatus.REMOVED;
            recipient.RemovedAt = now;
            recipient.UpdatedAt = now;
            await trustedRecipientMapper.SaveChangesAsync(cancellationToken);
        }

        return ToResponse(recipient);
    }

    private async Task<TrustedRecipient> GetTrackedOrThrowAsync(Guid trustedRecipientId, CancellationToken cancellationToken)
    {
        return await trustedRecipientMapper.GetByIdAsync(trustedRecipientId, cancellationToken)
            ?? throw new KeyNotFoundException("Trusted recipient not found.");
    }

    private async Task EnsureUserExistsAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (userId == DevUserId)
        {
            await trustedRecipientMapper.EnsureUserAccountAsync(userId, "dev-user-11111111@aegis.local", "Standard User", UserRole.USER, cancellationToken);
            return;
        }

        if (userId == DevAdminUserId)
        {
            await trustedRecipientMapper.EnsureUserAccountAsync(userId, "dev-admin-22222222@aegis.local", "Admin", UserRole.ADMINISTRATOR, cancellationToken);
            return;
        }

        if (userId == DevAuditorUserId)
        {
            await trustedRecipientMapper.EnsureUserAccountAsync(userId, "dev-auditor-33333333@aegis.local", "Auditor", UserRole.AUDITOR, cancellationToken);
            return;
        }

        if (!await trustedRecipientMapper.UserExistsAsync(userId, cancellationToken))
        {
            throw new KeyNotFoundException("User not found.");
        }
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
    Guid UserId,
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