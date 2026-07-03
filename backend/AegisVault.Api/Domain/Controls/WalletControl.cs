using System.Text.RegularExpressions;
using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Api.Domain.Controls;

public class WalletControl
{
    private static readonly Guid DevUserId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid DevAdminUserId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid DevAuditorUserId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly Regex AddressPattern = new("^0x[0-9a-fA-F]{40}$", RegexOptions.Compiled);

    private readonly IWalletProfileMapper walletProfileMapper;

    public WalletControl(IWalletProfileMapper walletProfileMapper)
    {
        this.walletProfileMapper = walletProfileMapper;
    }

    public async Task<WalletProfileResponse> CreateWalletProfileAsync(CreateWalletProfileRequest request, CancellationToken cancellationToken)
    {
        ValidateLabel(request.WalletLabel);
        ValidateAddress(request.WalletAddress);
        await EnsureUserExistsAsync(request.UserId, cancellationToken);

        var now = DateTimeOffset.UtcNow;
        var wallet = new WalletProfile
        {
            WalletProfileId = Guid.NewGuid(),
            UserId = request.UserId,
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
        return ToResponse(wallet);
    }

    public async Task<IReadOnlyList<WalletProfileResponse>> GetWalletProfilesAsync(Guid userId, bool includeInactive, CancellationToken cancellationToken)
    {
        var wallets = await walletProfileMapper.GetByUserIdAsync(userId, includeInactive, cancellationToken);
        return wallets.Select(ToResponse).ToList();
    }

    public async Task<WalletProfileResponse> GetWalletProfileAsync(Guid walletProfileId, CancellationToken cancellationToken)
    {
        var wallet = await GetTrackedOrThrowAsync(walletProfileId, cancellationToken);
        return ToResponse(wallet);
    }

    public async Task<WalletProfileResponse> EditWalletProfileAsync(Guid walletProfileId, UpdateWalletProfileRequest request, CancellationToken cancellationToken)
    {
        ValidateLabel(request.WalletLabel);
        var wallet = await GetTrackedOrThrowAsync(walletProfileId, cancellationToken);

        wallet.WalletLabel = request.WalletLabel.Trim();
        if (request.Metadata is not null)
        {
            wallet.Metadata = request.Metadata;
        }

        wallet.UpdatedAt = DateTimeOffset.UtcNow;
        await walletProfileMapper.SaveChangesAsync(cancellationToken);
        return ToResponse(wallet);
    }

    public async Task<WalletProfileResponse> DeactivateWalletProfileAsync(Guid walletProfileId, CancellationToken cancellationToken)
    {
        var wallet = await GetTrackedOrThrowAsync(walletProfileId, cancellationToken);
        if (wallet.IsActive)
        {
            var now = DateTimeOffset.UtcNow;
            wallet.IsActive = false;
            wallet.DeactivatedAt = now;
            wallet.OwnershipStatus = WalletOwnershipStatus.REVOKED;
            wallet.UpdatedAt = now;
            await walletProfileMapper.SaveChangesAsync(cancellationToken);
        }

        return ToResponse(wallet);
    }

    private async Task<WalletProfile> GetTrackedOrThrowAsync(Guid walletProfileId, CancellationToken cancellationToken)
    {
        return await walletProfileMapper.GetByIdAsync(walletProfileId, cancellationToken)
            ?? throw new KeyNotFoundException("Wallet profile not found.");
    }

    private async Task EnsureUserExistsAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (userId == DevUserId)
        {
            await walletProfileMapper.EnsureUserAccountAsync(userId, "dev-user-11111111@aegis.local", "Standard User", UserRole.USER, cancellationToken);
            return;
        }

        if (userId == DevAdminUserId)
        {
            await walletProfileMapper.EnsureUserAccountAsync(userId, "dev-admin-22222222@aegis.local", "Admin", UserRole.ADMINISTRATOR, cancellationToken);
            return;
        }

        if (userId == DevAuditorUserId)
        {
            await walletProfileMapper.EnsureUserAccountAsync(userId, "dev-auditor-33333333@aegis.local", "Auditor", UserRole.AUDITOR, cancellationToken);
            return;
        }

        if (!await walletProfileMapper.UserExistsAsync(userId, cancellationToken))
        {
            throw new KeyNotFoundException("User not found.");
        }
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
    Guid UserId,
    string WalletLabel,
    string WalletAddress,
    NetworkType Network,
    string? Metadata);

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