using System.Text.RegularExpressions;
using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Entities.Audit;
using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Api.Domain.Controls;

public class WalletControl
{
    private static readonly Regex AddressPattern = new("^0x[0-9a-fA-F]{40}$", RegexOptions.Compiled);

<<<<<<< HEAD
    private readonly iWalletProfileMapper walletProfileMapper;
    private readonly AuditLogControl? auditLogControl;

    public WalletControl(iWalletProfileMapper walletProfileMapper, AuditLogControl? auditLogControl = null)
=======
    private readonly IWalletProfileMapper walletProfileMapper;
    private readonly AuditLogControl? auditLogControl;

    public WalletControl(IWalletProfileMapper walletProfileMapper, AuditLogControl? auditLogControl = null)
>>>>>>> origin/dev
    {
        this.walletProfileMapper = walletProfileMapper;
        this.auditLogControl = auditLogControl;
    }

    public async Task<WalletProfileResponse> CreateWalletProfileAsync(Guid userId, CreateWalletProfileRequest request, CancellationToken cancellationToken)
    {
        ValidateLabel(request.WalletLabel);
        ValidateAddress(request.WalletAddress);

        var now = DateTimeOffset.UtcNow;
        var wallet = new WalletProfile
        {
            WalletProfileId = Guid.NewGuid(),
            UserId = userId,
            WalletLabel = request.WalletLabel.Trim(),
            WalletAddress = request.WalletAddress.Trim(),
            NetworkType = request.Network,
            Metadata = request.Metadata,
            OwnershipStatus = WalletOwnershipStatus.UNVERIFIED,
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now,
        };

        await walletProfileMapper.AddAsync(wallet, cancellationToken);
        await walletProfileMapper.SaveChangesAsync(cancellationToken);
        await auditLogControl.AppendSafeAsync(
            AuditEventType.WALLET_CREATED,
            AuditSeverity.LOW,
            "Wallet profile created.",
            userId,
            "USER",
            AuditTargetType.WALLET_PROFILE,
            wallet.WalletProfileId,
            new Dictionary<string, string?>
            {
                ["network"] = wallet.NetworkType.ToString(),
                ["walletAddressHash"] = AuditEventSafeAppender.Sha256Hex(wallet.WalletAddress),
                ["ownershipStatus"] = wallet.OwnershipStatus.ToString(),
            },
            cancellationToken);
        return ToResponse(wallet);
    }

    public async Task<IReadOnlyList<WalletProfileResponse>> GetWalletProfilesAsync(Guid userId, bool includeInactive, CancellationToken cancellationToken)
    {
        var wallets = await walletProfileMapper.GetByUserIdAsync(userId, includeInactive, cancellationToken);
        return wallets.Select(ToResponse).ToList();
    }

    public async Task<WalletProfileResponse> GetWalletProfileAsync(Guid userId, Guid walletProfileId, CancellationToken cancellationToken)
    {
        var wallet = await GetOwnedOrThrowAsync(userId, walletProfileId, cancellationToken);
        return ToResponse(wallet);
    }

    public async Task<WalletProfileResponse> EditWalletProfileAsync(Guid userId, Guid walletProfileId, UpdateWalletProfileRequest request, CancellationToken cancellationToken)
    {
        ValidateLabel(request.WalletLabel);
        var wallet = await GetOwnedOrThrowAsync(userId, walletProfileId, cancellationToken);

        wallet.WalletLabel = request.WalletLabel.Trim();
        if (request.Metadata is not null)
        {
            wallet.Metadata = request.Metadata;
        }

        wallet.UpdatedAt = DateTimeOffset.UtcNow;
        await walletProfileMapper.SaveChangesAsync(cancellationToken);
        await auditLogControl.AppendSafeAsync(
            AuditEventType.WALLET_UPDATED,
            AuditSeverity.LOW,
            "Wallet profile updated.",
            userId,
            "USER",
            AuditTargetType.WALLET_PROFILE,
            wallet.WalletProfileId,
            new Dictionary<string, string?>
            {
                ["network"] = wallet.NetworkType.ToString(),
                ["ownershipStatus"] = wallet.OwnershipStatus.ToString(),
            },
            cancellationToken);
        return ToResponse(wallet);
    }

    public async Task<WalletProfileResponse> DeactivateWalletProfileAsync(Guid userId, Guid walletProfileId, CancellationToken cancellationToken)
    {
        var wallet = await GetOwnedOrThrowAsync(userId, walletProfileId, cancellationToken);
        if (wallet.IsActive)
        {
            var now = DateTimeOffset.UtcNow;
            wallet.IsActive = false;
            wallet.DeactivatedAt = now;
            wallet.OwnershipStatus = WalletOwnershipStatus.REVOKED;
            wallet.UpdatedAt = now;
            await walletProfileMapper.SaveChangesAsync(cancellationToken);
            await auditLogControl.AppendSafeAsync(
                AuditEventType.WALLET_DEACTIVATED,
                AuditSeverity.MEDIUM,
                "Wallet profile deactivated.",
                userId,
                "USER",
                AuditTargetType.WALLET_PROFILE,
                wallet.WalletProfileId,
                new Dictionary<string, string?>
                {
                    ["network"] = wallet.NetworkType.ToString(),
                    ["ownershipStatus"] = wallet.OwnershipStatus.ToString(),
                },
                cancellationToken);
        }

        return ToResponse(wallet);
    }

    // "not found" for other users' wallets so ids can't be probed (IDOR guard)
    private async Task<WalletProfile> GetOwnedOrThrowAsync(Guid userId, Guid walletProfileId, CancellationToken cancellationToken)
    {
        var wallet = await walletProfileMapper.GetByIdAsync(walletProfileId, cancellationToken);
        if (wallet is null || wallet.UserId != userId)
        {
            throw new KeyNotFoundException("Wallet profile not found.");
        }

        return wallet;
    }

    private static void ValidateLabel(string label)
    {
        if (string.IsNullOrWhiteSpace(label))
        {
            throw new InvalidOperationException("Wallet label is required.");
        }
    }

    private static void ValidateAddress(string address)
    {
        if (string.IsNullOrWhiteSpace(address) || !AddressPattern.IsMatch(address.Trim()))
        {
            throw new InvalidOperationException("Wallet address must be a valid 0x-prefixed 40-character hex address.");
        }
    }

    private static WalletProfileResponse ToResponse(WalletProfile wallet)
    {
        return new WalletProfileResponse(
            wallet.WalletProfileId,
            wallet.UserId,
            wallet.WalletLabel,
            wallet.WalletAddress,
            wallet.NetworkType,
            wallet.Metadata,
            wallet.OwnershipStatus,
            wallet.IsActive,
            wallet.CreatedAt,
            wallet.UpdatedAt,
            wallet.DeactivatedAt);
    }
}

public sealed record CreateWalletProfileRequest(
    [System.ComponentModel.DataAnnotations.Required]
    [System.ComponentModel.DataAnnotations.StringLength(100, MinimumLength = 1)] string WalletLabel,
    [System.ComponentModel.DataAnnotations.Required]
    [System.ComponentModel.DataAnnotations.RegularExpression("^0x[0-9a-fA-F]{40}$")] string WalletAddress,
    NetworkType Network,
    [System.ComponentModel.DataAnnotations.StringLength(2000)] string? Metadata);

public sealed record UpdateWalletProfileRequest(
    string WalletLabel,
    string? Metadata);

public sealed record WalletProfileResponse(
    Guid WalletProfileId,
    Guid UserId,
    string WalletLabel,
    string WalletAddress,
    NetworkType NetworkType,
    string? Metadata,
    WalletOwnershipStatus OwnershipStatus,
    bool IsActive,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? DeactivatedAt);
