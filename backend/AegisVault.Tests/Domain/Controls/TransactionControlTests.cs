using AegisVault.Api.Domain.Controls;
using AegisVault.Api.Domain.Entities.App;
using AegisVault.Tests.Fakes;
using Xunit;

namespace AegisVault.Tests.Domain.Controls;

// FR-4.1: submit transactions. FR-4.2/4.3: every submission is risk-classified (no bypass, SFR-4.3).
// FR-4.4: high-risk submissions require a re-auth challenge before approval.
// FR-5.1 / SFR-5.1: users only ever see their own transactions.
public class TransactionControlTests
{
    private const string Recipient = "0x1234567890abcdef1234567890abcdef12345678";

    private readonly FakeTransactionRecordMapper _transactions = new();
    private readonly FakeRiskEvaluationReadMapper _riskRead = new();
    private readonly FakeWalletProfileMapper _wallets = new();
    private readonly ScriptedReauthentication _reauth = new();
    private readonly RecordingNotificationSender _notifications = new();

    private TransactionControl CreateControl()
    {
        var riskControl = new RiskEvaluationControl(
            new FakeSystemRiskParametersMapper(),
            new FakeUserRiskThresholdMapper(),
            new FakeRiskEvaluationWriteMapper(),
            new FakeTrustedRecipientMapper(),
            _transactions);
        return new TransactionControl(_transactions, _riskRead, _wallets, riskControl, _reauth, _notifications);
    }

    // a transaction is charged against an active wallet the user owns, so seed one to submit against
    private Guid SeedWallet(Guid userId)
    {
        var wallet = new WalletProfile
        {
            WalletProfileId = Guid.NewGuid(),
            UserId = userId,
            WalletLabel = "Primary",
            WalletAddress = Recipient,
            NetworkType = NetworkType.SEPOLIA,
            IsActive = true,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        };
        _wallets.Store.Add(wallet);
        return wallet.WalletProfileId;
    }

    private static SubmitTransactionRequest SubmitRequest(decimal amount, Guid walletProfileId, string recipient = Recipient)
        => new(walletProfileId, amount, NetworkType.SEPOLIA, recipient, DateTimeOffset.UtcNow);

    private TransactionRecord SeedTransaction(Guid userId, TransactionStatus status = TransactionStatus.APPROVED, Guid? walletProfileId = null, DateTimeOffset? timestamp = null)
    {
        var record = new TransactionRecord
        {
            TransactionId = Guid.NewGuid(),
            WalletProfileId = walletProfileId ?? Guid.NewGuid(),
            SubmittedByUserId = userId,
            Amount = 100m,
            NetworkType = NetworkType.SEPOLIA,
            RecipientAddress = Recipient,
            TransactionTimestamp = timestamp ?? DateTimeOffset.UtcNow,
            SourceType = TransactionSourceType.MANUAL,
            TransactionStatus = status,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        };
        _transactions.Store.Add(record);
        return record;
    }

    // ---- functional: submission + risk classification ----

    [Fact]
    public async Task SubmitTransactionAsync_LowishRisk_IsApprovedWithoutReauthChallenge()
    {
        var userId = Guid.NewGuid();
        var wallet = SeedWallet(userId);

        var result = await CreateControl().SubmitTransactionAsync(userId, SubmitRequest(100m, wallet), CancellationToken.None);

        Assert.Equal(TransactionStatus.APPROVED, result.TransactionStatus);
        Assert.Null(result.PendingReauthChallengeId);
        Assert.Equal(TransactionSourceType.MANUAL, _transactions.Store.Single().SourceType);
        Assert.Contains(_notifications.InApp, n => n.EventType == NotificationEventType.TRANSACTION_SUBMITTED);
    }

    [Fact]
    public async Task SubmitTransactionAsync_HighValue_RequiresApprovalAndIssuesReauthChallenge()
    {
        var userId = Guid.NewGuid();
        var wallet = SeedWallet(userId);

        // Default HIGH_VALUE_TRANSACTION_THRESHOLD is 10000, so 15000 classifies HIGH.
        var result = await CreateControl().SubmitTransactionAsync(userId, SubmitRequest(15000m, wallet), CancellationToken.None);

        Assert.Equal(TransactionStatus.PENDING_APPROVAL, result.TransactionStatus);
        Assert.NotNull(result.PendingReauthChallengeId);
        Assert.Contains(result.TransactionId, _reauth.InitiatedTransactionIds);
        Assert.Contains(_notifications.InApp, n => n.EventType == NotificationEventType.HIGH_RISK_TRANSACTION);
    }

    [Fact]
    public async Task SubmitTransactionAsync_BlankRecipient_Throws()
    {
        var userId = Guid.NewGuid();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateControl().SubmitTransactionAsync(userId, SubmitRequest(100m, Guid.NewGuid(), recipient: "   "), CancellationToken.None));

        Assert.Empty(_transactions.Store);
    }

    // ---- security: per-user isolation (SFR-5.1) ----

    [Fact]
    public async Task GetTransactionAsync_Owner_ReturnsRecord()
    {
        var userId = Guid.NewGuid();
        var record = SeedTransaction(userId);

        var result = await CreateControl().GetTransactionAsync(userId, record.TransactionId, CancellationToken.None);

        Assert.Equal(record.TransactionId, result.TransactionId);
    }

    [Fact]
    public async Task GetTransactionAsync_OtherUsersTransaction_ThrowsNotFound()
    {
        var owner = Guid.NewGuid();
        var record = SeedTransaction(owner);

        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => CreateControl().GetTransactionAsync(Guid.NewGuid(), record.TransactionId, CancellationToken.None));
    }

    [Fact]
    public async Task GetTransactionHistoryAsync_ReturnsOnlyRequestingUsersTransactions()
    {
        var userId = Guid.NewGuid();
        SeedTransaction(userId);
        SeedTransaction(userId);
        SeedTransaction(Guid.NewGuid()); // another user's transaction

        var history = await CreateControl().GetTransactionHistoryAsync(
            userId, new TransactionHistoryQuery(null, null, null, null), CancellationToken.None);

        Assert.Equal(2, history.Count);
        Assert.All(history, r => Assert.Contains(_transactions.Store, s => s.TransactionId == r.TransactionId && s.SubmittedByUserId == userId));
    }

    [Fact]
    public async Task GetTransactionHistoryAsync_FiltersByWalletAndStatus()
    {
        var userId = Guid.NewGuid();
        var wallet = Guid.NewGuid();
        SeedTransaction(userId, TransactionStatus.APPROVED, walletProfileId: wallet);
        SeedTransaction(userId, TransactionStatus.PENDING_APPROVAL, walletProfileId: wallet);
        SeedTransaction(userId, TransactionStatus.APPROVED, walletProfileId: Guid.NewGuid());

        var byWallet = await CreateControl().GetTransactionHistoryAsync(
            userId, new TransactionHistoryQuery(wallet, null, null, null), CancellationToken.None);
        var byWalletAndStatus = await CreateControl().GetTransactionHistoryAsync(
            userId, new TransactionHistoryQuery(wallet, null, null, TransactionStatus.APPROVED), CancellationToken.None);

        Assert.Equal(2, byWallet.Count);
        Assert.Single(byWalletAndStatus);
    }
}
