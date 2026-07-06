using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Api.Domain.Interfaces;

public interface iReauthentication
{
    Task<ReauthenticationChallenge> InitiateChallengeAsync(Guid userId, ReauthPurpose purpose, Guid? transactionId = null);
    // FR-4.4: high-risk re-auth is password + TOTP, not TOTP alone
    Task<bool> VerifyAndConsumeChallengeAsync(Guid challengeId, string password, string authenticatorCode);
}
