using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Entities.App;
using AegisVault.Api.Domain.Interfaces;

namespace AegisVault.Tests.Fakes;

// In-memory iTransactionRecordMapper.
public class FakeTransactionRecordMapper : iTransactionRecordMapper
{
    public List<TransactionRecord> Store { get; } = new();

    public Task InsertTransactionRecordAsync(TransactionRecord record, CancellationToken cancellationToken)
    {
        Store.Add(record);
        return Task.CompletedTask;
    }

    public Task<bool> TransactionHashExistsAsync(string transactionHash, CancellationToken cancellationToken)
        => Task.FromResult(Store.Any(r => string.Equals(r.TransactionHash, transactionHash, StringComparison.OrdinalIgnoreCase)));

    public Task<TransactionRecord?> FindTransactionByIdAsync(Guid transactionId, CancellationToken cancellationToken)
        => Task.FromResult(Store.FirstOrDefault(r => r.TransactionId == transactionId));

    public Task<IReadOnlyList<TransactionRecord>> FindTransactionsByUserIdAsync(Guid userId, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<TransactionRecord>>(Store.Where(r => r.SubmittedByUserId == userId).ToList());

    public Task<IReadOnlyList<TransactionRecord>> FindTransactionsByWalletProfileIdAsync(Guid walletProfileId, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<TransactionRecord>>(Store.Where(r => r.WalletProfileId == walletProfileId).ToList());

    public Task UpdateTransactionStatusAsync(Guid transactionId, TransactionStatus status, CancellationToken cancellationToken)
    {
        var record = Store.FirstOrDefault(r => r.TransactionId == transactionId);
        if (record is not null)
        {
            record.TransactionStatus = status;
        }
        return Task.CompletedTask;
    }

    public Task<int> CountRecentHighValueAsync(Guid userId, decimal minAmount, DateTimeOffset since, CancellationToken cancellationToken)
        => Task.FromResult(Store.Count(r => r.SubmittedByUserId == userId
                                         && r.Amount >= minAmount
                                         && r.CreatedAt >= since));
}

// In-memory iTransactionApprovalMapper.
public class FakeTransactionApprovalMapper : iTransactionApprovalMapper
{
    public List<TransactionApproval> Store { get; } = new();

    public Task InsertApprovalAsync(TransactionApproval approval, CancellationToken cancellationToken)
    {
        Store.Add(approval);
        return Task.CompletedTask;
    }
}

// In-memory iRiskEvaluationReadMapper backed by a keyed store the test can populate.
public class FakeRiskEvaluationReadMapper : iRiskEvaluationReadMapper
{
    public Dictionary<Guid, RiskEvaluation> Store { get; } = new();

    public Task<RiskEvaluation?> FindCurrentByTransactionIdAsync(Guid transactionId, CancellationToken cancellationToken)
        => Task.FromResult(Store.GetValueOrDefault(transactionId));

    public Task<IReadOnlyDictionary<Guid, RiskEvaluation>> FindCurrentByTransactionIdsAsync(IReadOnlyCollection<Guid> transactionIds, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyDictionary<Guid, RiskEvaluation>>(
            Store.Where(kv => transactionIds.Contains(kv.Key)).ToDictionary(kv => kv.Key, kv => kv.Value));
}

// In-memory iRiskEvaluationWriteMapper (captures persisted evaluations).
public class FakeRiskEvaluationWriteMapper : iRiskEvaluationWriteMapper
{
    public List<RiskEvaluation> Inserted { get; } = new();

    public Task InsertRiskEvaluationAsync(RiskEvaluation evaluation, CancellationToken cancellationToken)
    {
        Inserted.Add(evaluation);
        return Task.CompletedTask;
    }
}

// Scriptable iReauthentication: VerifyResult decides pass/fail; records what it was asked to verify
// so tests can assert the challenge id actually flows through (SFR-4.5 binding).
public class ScriptedReauthentication : iReauthentication
{
    public bool VerifyResult { get; set; } = true;
    public List<Guid> InitiatedTransactionIds { get; } = new();
    public List<Guid> VerifiedChallengeIds { get; } = new();
    public Guid? LastExpectedUserId { get; private set; }
    public Guid? LastExpectedTransactionId { get; private set; }
    public ReauthPurpose? LastExpectedPurpose { get; private set; }

    public Task<ReauthenticationChallenge> InitiateChallengeAsync(Guid userId, ReauthPurpose purpose, Guid? transactionId = null)
    {
        if (transactionId.HasValue)
        {
            InitiatedTransactionIds.Add(transactionId.Value);
        }

        return Task.FromResult(new ReauthenticationChallenge
        {
            ReauthChallengeId = Guid.NewGuid(),
            UserId = userId,
            TransactionId = transactionId,
            Purpose = purpose,
            Status = ChallengeStatus.PENDING,
            CreatedAt = DateTimeOffset.UtcNow,
            ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(5),
        });
    }

    public Task<bool> VerifyAndConsumeChallengeAsync(
        Guid challengeId,
        string password,
        string authenticatorCode,
        Guid? expectedUserId = null,
        Guid? expectedTransactionId = null,
        ReauthPurpose? expectedPurpose = null)
    {
        VerifiedChallengeIds.Add(challengeId);
        LastExpectedUserId = expectedUserId;
        LastExpectedTransactionId = expectedTransactionId;
        LastExpectedPurpose = expectedPurpose;
        return Task.FromResult(VerifyResult);
    }
}
