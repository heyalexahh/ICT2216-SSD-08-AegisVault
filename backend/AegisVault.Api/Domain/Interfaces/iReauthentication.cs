using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Api.Domain.Interfaces;

public interface iReauthentication
{
    Task<ReauthenticationChallenge> InitiateChallengeAsync(Guid userId, ReauthPurpose purpose, Guid? transactionId = null);
<<<<<<< HEAD
    // high-risk re-auth is password + TOTP, not TOTP alone (FR-4.4). The caller says what the
    // challenge was minted for (user/txn/purpose); if it doesn't match, we reject - so a challenge
    // for one action can't be reused to approve another (SFR-4.5).
    Task<bool> VerifyAndConsumeChallengeAsync(
        Guid challengeId,
        string password,
        string authenticatorCode,
        Guid? expectedUserId = null,
        Guid? expectedTransactionId = null,
        ReauthPurpose? expectedPurpose = null);
=======
    Task<bool> VerifyAndConsumeChallengeAsync(Guid challengeId, string authenticatorCode);
>>>>>>> origin/dev
}
