using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Api.Domain.Interfaces;

public interface iReauthentication
{
    Task<ReauthenticationChallenge> InitiateChallengeAsync(Guid userId, ReauthPurpose purpose, Guid? transactionId = null);
    Task<bool> VerifyAndConsumeChallengeAsync(Guid challengeId, string authenticatorCode);
}
