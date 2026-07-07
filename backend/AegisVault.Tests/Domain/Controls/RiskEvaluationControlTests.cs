using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Controls;
using AegisVault.Api.Domain.Entities.App;
using AegisVault.Tests.Fakes;
using Xunit;

namespace AegisVault.Tests.Domain.Controls;

// FR-4.2 / FR-4.3: transactions get classified LOW/MEDIUM/HIGH/CRITICAL against the rule set
public class RiskEvaluationControlTests
{
    private const string TrustedAddress = "0xaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private const string UnknownAddress = "0xbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";

    private readonly FakeSystemRiskParametersMapper _systemParameters = new();
    private readonly FakeUserRiskThresholdMapper _userThresholds = new();
    private readonly FakeTrustedRecipientMapper _recipients = new();
    private readonly CapturingRiskEvaluationWriteMapper _writes = new();

    private sealed class CapturingRiskEvaluationWriteMapper : iRiskEvaluationWriteMapper
    {
        public List<RiskEvaluation> Inserted { get; } = new();

        public Task InsertRiskEvaluationAsync(RiskEvaluation evaluation, CancellationToken cancellationToken)
        {
            Inserted.Add(evaluation);
            return Task.CompletedTask;
        }
    }

    private RiskEvaluationControl CreateControl()
        => new(_systemParameters, _userThresholds, _writes, _recipients, new FakeTransactionRecordMapper());

    private static TransactionRecord Record(decimal amount, string recipient) => new()
    {
        TransactionId = Guid.NewGuid(),
        WalletProfileId = Guid.NewGuid(),
        Amount = amount,
        RecipientAddress = recipient,
        NetworkType = NetworkType.SEPOLIA,
        TransactionStatus = TransactionStatus.SUBMITTED,
    };

    private void SeedTrusted(Guid userId)
    {
        _recipients.Store.Add(new TrustedRecipient
        {
            TrustedRecipientId = Guid.NewGuid(),
            UserId = userId,
            RecipientLabel = "Known",
            RecipientAddress = TrustedAddress,
            NetworkType = NetworkType.SEPOLIA,
            Status = RecipientStatus.ACTIVE,
        });
    }

    [Fact]
    public async Task SmallAmountToTrustedRecipientIsLow()
    {
        var userId = Guid.NewGuid();
        SeedTrusted(userId);

        var evaluation = await CreateControl().CreateRiskEvaluationAsync(Record(100m, TrustedAddress), userId, CancellationToken.None);

        Assert.Equal(RiskLevel.LOW, evaluation.RiskLevel);
        Assert.Contains("trusted recipient list", evaluation.ReasonSummary);
    }

    [Fact]
    public async Task UntrustedRecipientEscalatesOneTier()
    {
        var userId = Guid.NewGuid();
        SeedTrusted(userId);

        var evaluation = await CreateControl().CreateRiskEvaluationAsync(Record(100m, UnknownAddress), userId, CancellationToken.None);

        Assert.Equal(RiskLevel.MEDIUM, evaluation.RiskLevel);
        Assert.Contains("not on the trusted recipient list", evaluation.ReasonSummary);
    }

    [Fact]
    public async Task HighValueAmountIsClassifiedHigh()
    {
        var userId = Guid.NewGuid();
        SeedTrusted(userId);

        // Default HIGH_VALUE_TRANSACTION_THRESHOLD is 10000.
        var evaluation = await CreateControl().CreateRiskEvaluationAsync(Record(15000m, TrustedAddress), userId, CancellationToken.None);

        Assert.Equal(RiskLevel.HIGH, evaluation.RiskLevel);
    }

    [Fact]
    public async Task EvaluationIsPersistedWithRuleVersionAndSnapshot()
    {
        var userId = Guid.NewGuid();

        var evaluation = await CreateControl().CreateRiskEvaluationAsync(Record(5000m, UnknownAddress), userId, CancellationToken.None);

        var stored = Assert.Single(_writes.Inserted);
        Assert.Equal(evaluation.RiskEvaluationId, stored.RiskEvaluationId);
        Assert.Equal("composite-rules-v3", stored.RuleVersion);
        Assert.Contains("untrustedRecipient", stored.ThresholdSnapshot);
    }
}
