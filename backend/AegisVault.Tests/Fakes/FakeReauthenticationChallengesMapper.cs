using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Tests.Fakes;

// In-memory iReauthenticationChallengesMapper. Stores the actual challenge instances so a test
// can observe status transitions (PENDING -> VERIFIED/FAILED/EXPIRED).
public class FakeReauthenticationChallengesMapper : iReauthenticationChallengesMapper
{
    public List<ReauthenticationChallenge> Store { get; } = new();

    public Task<ReauthenticationChallenge?> FindChallengeByIdAsync(Guid challengeId)
        => Task.FromResult(Store.FirstOrDefault(c => c.ReauthChallengeId == challengeId));

    public Task InsertChallengeAsync(ReauthenticationChallenge challenge)
    {
        // The real mapper persists a snapshot here; the control then overwrites the passed-in
        // instance's token-hash field with the raw token for return. Clone so the stored copy
        // keeps the hashed token, matching production behaviour on a later reload.
        Store.Add(new ReauthenticationChallenge
        {
            ReauthChallengeId = challenge.ReauthChallengeId,
            UserId = challenge.UserId,
            TransactionId = challenge.TransactionId,
            ChallengeTokenHash = challenge.ChallengeTokenHash,
            Purpose = challenge.Purpose,
            Status = challenge.Status,
            CreatedAt = challenge.CreatedAt,
            ExpiresAt = challenge.ExpiresAt,
            ConsumedAt = challenge.ConsumedAt,
        });
        return Task.CompletedTask;
    }

    public Task UpdateChallengeStatusAsync(Guid challengeId, ChallengeStatus status)
    {
        var challenge = Store.FirstOrDefault(c => c.ReauthChallengeId == challengeId);
        if (challenge is not null)
        {
            challenge.Status = status;
        }
        return Task.CompletedTask;
    }
}
