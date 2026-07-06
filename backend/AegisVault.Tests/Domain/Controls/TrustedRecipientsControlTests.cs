using AegisVault.Api.Domain.Controls;
using AegisVault.Api.Domain.Entities.App;
using AegisVault.Tests.Fakes;
using Xunit;

namespace AegisVault.Tests.Domain.Controls;

// FR-3.1-3.4: trusted recipient CRUD. SFR-3.1: address format. SFR-3.2: per-user isolation.
// SFR-5.2 / NFR-3.3: notifications carry only a masked address, never the full value.
public class TrustedRecipientsControlTests
{
    private const string ValidAddress = "0x1234567890abcdef1234567890abcdef12345678";

    private readonly FakeTrustedRecipientMapper _recipients = new();
    private readonly RecordingNotificationSender _notifications = new();

    private TrustedRecipientsControl CreateControl() => new(_recipients, _notifications);

    private static CreateTrustedRecipientRequest CreateRequest(string label = "Alice", string address = ValidAddress, string? remarks = null)
        => new(label, address, NetworkType.SEPOLIA, remarks);

    private TrustedRecipient SeedRecipient(Guid userId, RecipientStatus status = RecipientStatus.ACTIVE)
    {
        var recipient = new TrustedRecipient
        {
            TrustedRecipientId = Guid.NewGuid(),
            UserId = userId,
            RecipientLabel = "Seeded",
            RecipientAddress = ValidAddress,
            NetworkType = NetworkType.SEPOLIA,
            Status = status,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        };
        _recipients.Store.Add(recipient);
        return recipient;
    }

    // ---- functional ----

    [Fact]
    public async Task AddTrustedRecipientAsync_ValidRequest_PersistsActiveAndNotifies()
    {
        var userId = Guid.NewGuid();

        var result = await CreateControl().AddTrustedRecipientAsync(userId, CreateRequest(), CancellationToken.None);

        Assert.Equal(RecipientStatus.ACTIVE, result.Status);
        Assert.Single(_recipients.Store);
        Assert.Single(_notifications.InApp);
        Assert.Single(_notifications.Emails);
    }

    [Fact]
    public async Task AddTrustedRecipientAsync_NotificationMasksAddress_NeverLeaksFullAddress()
    {
        var userId = Guid.NewGuid();

        await CreateControl().AddTrustedRecipientAsync(userId, CreateRequest(), CancellationToken.None);

        foreach (var sent in _notifications.InApp.Concat(_notifications.Emails))
        {
            Assert.DoesNotContain(ValidAddress, sent.Message);
            Assert.Contains("0x1234...5678", sent.Message);
        }
    }

    [Fact]
    public async Task GetTrustedRecipientsAsync_ReturnsOnlyOwnersActiveEntries()
    {
        var userId = Guid.NewGuid();
        SeedRecipient(userId);
        SeedRecipient(userId, RecipientStatus.REMOVED);
        SeedRecipient(Guid.NewGuid()); // another user's

        var result = await CreateControl().GetTrustedRecipientsAsync(userId, CancellationToken.None);

        var single = Assert.Single(result);
        Assert.Equal(userId, single.UserId);
        Assert.Equal(RecipientStatus.ACTIVE, single.Status);
    }

    [Fact]
    public async Task EditTrustedRecipientAsync_OwnerUpdatesLabelAndRemarks()
    {
        var userId = Guid.NewGuid();
        var recipient = SeedRecipient(userId);

        var result = await CreateControl().EditTrustedRecipientAsync(
            userId, recipient.TrustedRecipientId, new UpdateTrustedRecipientRequest("Bob", "changed"), CancellationToken.None);

        Assert.Equal("Bob", result.RecipientLabel);
        Assert.Equal("changed", result.Remarks);
    }

    [Fact]
    public async Task EditTrustedRecipientAsync_RemovedRecipient_Throws()
    {
        var userId = Guid.NewGuid();
        var recipient = SeedRecipient(userId, RecipientStatus.REMOVED);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateControl().EditTrustedRecipientAsync(userId, recipient.TrustedRecipientId, new UpdateTrustedRecipientRequest("X", null), CancellationToken.None));
    }

    [Fact]
    public async Task RemoveTrustedRecipientAsync_MarksRemovedWithTimestampAndNotifies()
    {
        var userId = Guid.NewGuid();
        var recipient = SeedRecipient(userId);

        var result = await CreateControl().RemoveTrustedRecipientAsync(userId, recipient.TrustedRecipientId, CancellationToken.None);

        Assert.Equal(RecipientStatus.REMOVED, result.Status);
        Assert.NotNull(result.RemovedAt);
        Assert.Single(_notifications.InApp);
    }

    [Fact]
    public async Task RemoveTrustedRecipientAsync_AlreadyRemoved_IsIdempotentAndDoesNotRenotify()
    {
        var userId = Guid.NewGuid();
        var recipient = SeedRecipient(userId, RecipientStatus.REMOVED);

        var result = await CreateControl().RemoveTrustedRecipientAsync(userId, recipient.TrustedRecipientId, CancellationToken.None);

        Assert.Equal(RecipientStatus.REMOVED, result.Status);
        Assert.Empty(_notifications.InApp);
    }

    // ---- security (SFR-3.1: address format) ----

    [Theory]
    [InlineData("nope")]
    [InlineData("0xabc")]
    [InlineData("0xZZZZ567890abcdef1234567890abcdef12345678")]
    [InlineData("")]
    public async Task AddTrustedRecipientAsync_MalformedAddress_ThrowsAndPersistsNothing(string badAddress)
    {
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateControl().AddTrustedRecipientAsync(Guid.NewGuid(), CreateRequest(address: badAddress), CancellationToken.None));

        Assert.Empty(_recipients.Store);
        Assert.Empty(_notifications.InApp);
    }

    [Fact]
    public async Task AddTrustedRecipientAsync_BlankLabel_Throws()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateControl().AddTrustedRecipientAsync(Guid.NewGuid(), CreateRequest(label: "  "), CancellationToken.None));
    }

    // ---- security (SFR-3.2: per-user isolation) ----

    [Fact]
    public async Task EditTrustedRecipientAsync_OtherUsersRecipient_ThrowsNotFoundAndLeavesUnchanged()
    {
        var owner = Guid.NewGuid();
        var recipient = SeedRecipient(owner);
        var attacker = Guid.NewGuid();

        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => CreateControl().EditTrustedRecipientAsync(attacker, recipient.TrustedRecipientId, new UpdateTrustedRecipientRequest("Hijacked", null), CancellationToken.None));

        Assert.Equal("Seeded", _recipients.Store.Single().RecipientLabel);
    }

    [Fact]
    public async Task RemoveTrustedRecipientAsync_OtherUsersRecipient_ThrowsNotFoundAndLeavesActive()
    {
        var owner = Guid.NewGuid();
        var recipient = SeedRecipient(owner);
        var attacker = Guid.NewGuid();

        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => CreateControl().RemoveTrustedRecipientAsync(attacker, recipient.TrustedRecipientId, CancellationToken.None));

        Assert.Equal(RecipientStatus.ACTIVE, _recipients.Store.Single().Status);
    }
}
