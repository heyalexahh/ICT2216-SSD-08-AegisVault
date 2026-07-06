using AegisVault.Api.Domain.Controls;
using AegisVault.Api.Domain.Entities.App;
using AegisVault.Tests.Fakes;
using Xunit;

namespace AegisVault.Tests.Domain.Controls;

// FR-2.1-2.4: wallet profile CRUD. SFR-2.1: address format validation. SFR-2.2: strict per-user
// isolation on view/edit/deactivate. Audit control is optional (AppendSafeAsync no-ops on null).
public class WalletControlTests
{
    private const string ValidAddress = "0x1234567890abcdef1234567890abcdef12345678";

    private readonly FakeWalletProfileMapper _wallets = new();

    private WalletControl CreateControl() => new(_wallets);

    private static CreateWalletProfileRequest CreateRequest(string label = "Main", string address = ValidAddress, string? metadata = null)
        => new(label, address, NetworkType.SEPOLIA, metadata);

    private WalletProfile SeedWallet(Guid userId, bool isActive = true)
    {
        var wallet = new WalletProfile
        {
            WalletProfileId = Guid.NewGuid(),
            UserId = userId,
            WalletLabel = "Seeded",
            WalletAddress = ValidAddress,
            NetworkType = NetworkType.SEPOLIA,
            OwnershipStatus = WalletOwnershipStatus.UNVERIFIED,
            IsActive = isActive,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        };
        _wallets.Store.Add(wallet);
        return wallet;
    }

    // ---- functional ----

    [Fact]
    public async Task CreateWalletProfileAsync_ValidRequest_PersistsUnverifiedActiveWallet()
    {
        var userId = Guid.NewGuid();

        var result = await CreateControl().CreateWalletProfileAsync(userId, CreateRequest(), CancellationToken.None);

        Assert.Equal(userId, result.UserId);
        Assert.Equal(WalletOwnershipStatus.UNVERIFIED, result.OwnershipStatus);
        Assert.True(result.IsActive);
        Assert.Single(_wallets.Store);
    }

    [Fact]
    public async Task CreateWalletProfileAsync_TrimsLabelAndAddress()
    {
        var userId = Guid.NewGuid();

        var result = await CreateControl().CreateWalletProfileAsync(userId, CreateRequest(label: "  Main  ", address: $"  {ValidAddress}  "), CancellationToken.None);

        Assert.Equal("Main", result.WalletLabel);
        Assert.Equal(ValidAddress, result.WalletAddress);
    }

    [Fact]
    public async Task GetWalletProfilesAsync_ReturnsOnlyRequestingUsersWallets()
    {
        var userId = Guid.NewGuid();
        SeedWallet(userId);
        SeedWallet(userId);
        SeedWallet(Guid.NewGuid()); // another user's wallet

        var result = await CreateControl().GetWalletProfilesAsync(userId, includeInactive: true, CancellationToken.None);

        Assert.Equal(2, result.Count);
        Assert.All(result, w => Assert.Equal(userId, w.UserId));
    }

    [Fact]
    public async Task GetWalletProfilesAsync_ExcludesInactiveUnlessRequested()
    {
        var userId = Guid.NewGuid();
        SeedWallet(userId, isActive: true);
        SeedWallet(userId, isActive: false);

        var active = await CreateControl().GetWalletProfilesAsync(userId, includeInactive: false, CancellationToken.None);
        var all = await CreateControl().GetWalletProfilesAsync(userId, includeInactive: true, CancellationToken.None);

        Assert.Single(active);
        Assert.Equal(2, all.Count);
    }

    [Fact]
    public async Task EditWalletProfileAsync_OwnerUpdatesLabelAndMetadata()
    {
        var userId = Guid.NewGuid();
        var wallet = SeedWallet(userId);

        var result = await CreateControl().EditWalletProfileAsync(
            userId, wallet.WalletProfileId, new UpdateWalletProfileRequest("Renamed", "note"), CancellationToken.None);

        Assert.Equal("Renamed", result.WalletLabel);
        Assert.Equal("note", result.Metadata);
    }

    [Fact]
    public async Task DeactivateWalletProfileAsync_MarksInactiveRevokedWithTimestamp()
    {
        var userId = Guid.NewGuid();
        var wallet = SeedWallet(userId);

        var result = await CreateControl().DeactivateWalletProfileAsync(userId, wallet.WalletProfileId, CancellationToken.None);

        Assert.False(result.IsActive);
        Assert.Equal(WalletOwnershipStatus.REVOKED, result.OwnershipStatus);
        Assert.NotNull(result.DeactivatedAt);
    }

    // ---- security (SFR-2.1: address format) ----

    [Theory]
    [InlineData("not-an-address")]
    [InlineData("0x123")]                                          // too short
    [InlineData("1234567890abcdef1234567890abcdef12345678")]      // missing 0x
    [InlineData("0xZZZZ567890abcdef1234567890abcdef12345678")]    // non-hex
    [InlineData("")]
    public async Task CreateWalletProfileAsync_MalformedAddress_ThrowsAndPersistsNothing(string badAddress)
    {
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateControl().CreateWalletProfileAsync(Guid.NewGuid(), CreateRequest(address: badAddress), CancellationToken.None));

        Assert.Empty(_wallets.Store);
    }

    [Fact]
    public async Task CreateWalletProfileAsync_BlankLabel_Throws()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateControl().CreateWalletProfileAsync(Guid.NewGuid(), CreateRequest(label: "   "), CancellationToken.None));
    }

    // ---- security (SFR-2.2: per-user isolation / IDOR) ----

    [Fact]
    public async Task GetWalletProfileAsync_OtherUsersWallet_ThrowsNotFound()
    {
        var owner = Guid.NewGuid();
        var wallet = SeedWallet(owner);
        var attacker = Guid.NewGuid();

        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => CreateControl().GetWalletProfileAsync(attacker, wallet.WalletProfileId, CancellationToken.None));
    }

    [Fact]
    public async Task EditWalletProfileAsync_OtherUsersWallet_ThrowsNotFoundAndLeavesWalletUnchanged()
    {
        var owner = Guid.NewGuid();
        var wallet = SeedWallet(owner);
        var attacker = Guid.NewGuid();

        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => CreateControl().EditWalletProfileAsync(attacker, wallet.WalletProfileId, new UpdateWalletProfileRequest("Hijacked", null), CancellationToken.None));

        Assert.Equal("Seeded", _wallets.Store.Single().WalletLabel);
    }

    [Fact]
    public async Task DeactivateWalletProfileAsync_OtherUsersWallet_ThrowsNotFoundAndLeavesWalletActive()
    {
        var owner = Guid.NewGuid();
        var wallet = SeedWallet(owner);
        var attacker = Guid.NewGuid();

        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => CreateControl().DeactivateWalletProfileAsync(attacker, wallet.WalletProfileId, CancellationToken.None));

        Assert.True(_wallets.Store.Single().IsActive);
    }
}
