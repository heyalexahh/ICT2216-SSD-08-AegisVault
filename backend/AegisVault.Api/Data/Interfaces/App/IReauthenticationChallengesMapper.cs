using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Api.Data.Interfaces.App;

public interface IReauthenticationChallengesMapper
{
    Task<ReauthenticationChallenge?> FindChallengeByIdAsync(Guid challengeId);
    Task InsertChallengeAsync(ReauthenticationChallenge challenge);
    Task UpdateChallengeStatusAsync(Guid challengeId, ChallengeStatus status);
}
