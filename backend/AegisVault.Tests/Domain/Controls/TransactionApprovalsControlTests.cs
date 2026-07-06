using AegisVault.Api.Domain.Controls;
using AegisVault.Api.Domain.Entities.App;
using AegisVault.Tests.Fakes;
using Xunit;

namespace AegisVault.Tests.Domain.Controls;

// FR-4.4: high-risk transactions require password + TOTP re-authentication before approval.
// The control delegates verification to iReauthentication (which enforces SFR-4.5 binding /
// SFR-4.6 single-use); here we assert the approval workflow and per-user isolation.
public class TransactionApprovalsControlTests
{
    private readonly FakeTransactionRecordMapper _transactions = new();
    private readonly FakeTransactionApprovalMapper _approvals = new();
    private readonly ScriptedReauthentication _reauth = new();
    private readonly RecordingNotificationSender _notifications = new();

    private TransactionApprovalsControl CreateControl() => new(_transactions, _approvals, _reauth, _notifications);

    private TransactionRecord SeedPending(Guid userId, TransactionStatus status = TransactionStatus.PENDING_APPROVAL)
    {
        var record = new TransactionRecord
        {
            TransactionId = Guid.NewGuid(),
            WalletProfileId = Guid.NewGuid(),
            SubmittedByUserId = userId,
            Amount = 15000m,
            NetworkType = NetworkType.SEPOLIA,
            RecipientAddress = "0x1234567890abcdef1234567890abcdef12345678",
            TransactionStatus = status,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        };
        _transactions.Store.Add(record);
        return record;
    }

    private static ApproveTransactionRequest ApproveRequest(Guid challengeId)
        => new(challengeId, "P@ssw0rd-correct", "123456", "looks good");

    // ---- approval ----

    [Fact]
    public async Task ApproveTransactionAsync_ValidReauth_ApprovesRecordsAndNotifies()
    {
        var userId = Guid.NewGuid();
        var tx = SeedPending(userId);
        var challengeId = Guid.NewGuid();
        _reauth.VerifyResult = true;

        var result = await CreateControl().ApproveTransactionAsync(userId, tx.TransactionId, ApproveRequest(challengeId), CancellationToken.None);

        Assert.Equal(ApprovalStatus.APPROVED, result.ApprovalStatus);
        Assert.Equal(TransactionStatus.APPROVED, _transactions.Store.Single().TransactionStatus);
        Assert.Equal(ApprovalStatus.APPROVED, _approvals.Store.Single().ApprovalStatus);
        // The exact challenge id from the request must be what gets verified/consumed (SFR-4.5).
        Assert.Contains(challengeId, _reauth.VerifiedChallengeIds);
        Assert.Contains(_notifications.InApp, n => n.EventType == NotificationEventType.TRANSACTION_APPROVED);
        Assert.Single(_notifications.Emails);
    }

    [Fact]
    public async Task ApproveTransactionAsync_FailedReauth_RejectsTransactionAndThrows()
    {
        var userId = Guid.NewGuid();
        var tx = SeedPending(userId);
        _reauth.VerifyResult = false;

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateControl().ApproveTransactionAsync(userId, tx.TransactionId, ApproveRequest(Guid.NewGuid()), CancellationToken.None));

        Assert.Equal(TransactionStatus.REJECTED, _transactions.Store.Single().TransactionStatus);
        Assert.Contains(_approvals.Store, a => a.ApprovalStatus == ApprovalStatus.REJECTED);
    }

    [Fact]
    public async Task ApproveTransactionAsync_NonPendingTransaction_Throws()
    {
        var userId = Guid.NewGuid();
        var tx = SeedPending(userId, TransactionStatus.APPROVED);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateControl().ApproveTransactionAsync(userId, tx.TransactionId, ApproveRequest(Guid.NewGuid()), CancellationToken.None));
    }

    [Fact]
    public async Task ApproveTransactionAsync_OtherUsersTransaction_ThrowsNotFoundAndDoesNotReauth()
    {
        var owner = Guid.NewGuid();
        var tx = SeedPending(owner);

        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => CreateControl().ApproveTransactionAsync(Guid.NewGuid(), tx.TransactionId, ApproveRequest(Guid.NewGuid()), CancellationToken.None));

        Assert.Empty(_reauth.VerifiedChallengeIds);
        Assert.Equal(TransactionStatus.PENDING_APPROVAL, _transactions.Store.Single().TransactionStatus);
    }

    // ---- rejection ----

    [Fact]
    public async Task RejectTransactionAsync_Pending_MarksRejected()
    {
        var userId = Guid.NewGuid();
        var tx = SeedPending(userId);

        var result = await CreateControl().RejectTransactionAsync(userId, tx.TransactionId, new RejectTransactionRequest(Guid.NewGuid(), "changed my mind"), CancellationToken.None);

        Assert.Equal(TransactionStatus.REJECTED, result.TransactionStatus);
        Assert.Equal(TransactionStatus.REJECTED, _transactions.Store.Single().TransactionStatus);
        Assert.Equal(ApprovalStatus.REJECTED, _approvals.Store.Single().ApprovalStatus);
    }

    [Fact]
    public async Task RejectTransactionAsync_OtherUsersTransaction_ThrowsNotFound()
    {
        var owner = Guid.NewGuid();
        var tx = SeedPending(owner);

        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => CreateControl().RejectTransactionAsync(Guid.NewGuid(), tx.TransactionId, new RejectTransactionRequest(Guid.NewGuid(), null), CancellationToken.None));

        Assert.Equal(TransactionStatus.PENDING_APPROVAL, _transactions.Store.Single().TransactionStatus);
    }

    [Fact]
    public async Task RejectTransactionAsync_NonPendingTransaction_Throws()
    {
        var userId = Guid.NewGuid();
        var tx = SeedPending(userId, TransactionStatus.APPROVED);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateControl().RejectTransactionAsync(userId, tx.TransactionId, new RejectTransactionRequest(Guid.NewGuid(), null), CancellationToken.None));
    }
}
