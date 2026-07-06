using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Entities.App;
using AegisVault.Api.Domain.Interfaces;

namespace AegisVault.Api.Services.App;

public class AuthenticatorAdapter : iReauthentication
{
    private readonly ReauthenticationControl reauthenticationControl;
<<<<<<< HEAD
    private readonly iReauthenticationChallengesMapper challengeMapper;
    private readonly AuthenticationControl authenticationControl;
    private readonly iUserCredentialMapper credentialMapper;

    public AuthenticatorAdapter(
        ReauthenticationControl reauthenticationControl,
        iReauthenticationChallengesMapper challengeMapper,
        AuthenticationControl authenticationControl,
        iUserCredentialMapper credentialMapper)
=======
    private readonly IReauthenticationChallengesMapper challengeMapper;
    private readonly AuthenticationControl authenticationControl;

    public AuthenticatorAdapter(
        ReauthenticationControl reauthenticationControl,
        IReauthenticationChallengesMapper challengeMapper,
        AuthenticationControl authenticationControl)
>>>>>>> origin/dev
    {
        this.reauthenticationControl = reauthenticationControl;
        this.challengeMapper = challengeMapper;
        this.authenticationControl = authenticationControl;
<<<<<<< HEAD
        this.credentialMapper = credentialMapper;
=======
>>>>>>> origin/dev
    }

    public Task<ReauthenticationChallenge> InitiateChallengeAsync(
        Guid userId,
        ReauthPurpose purpose,
        Guid? transactionId = null)
    {
        return reauthenticationControl.InitiateChallengeAsync(userId, purpose, transactionId);
    }

<<<<<<< HEAD
    public async Task<bool> VerifyAndConsumeChallengeAsync(
        Guid challengeId,
        string password,
        string authenticatorCode,
        Guid? expectedUserId = null,
        Guid? expectedTransactionId = null,
        ReauthPurpose? expectedPurpose = null)
=======
    public async Task<bool> VerifyAndConsumeChallengeAsync(Guid challengeId, string authenticatorCode)
>>>>>>> origin/dev
    {
        var challenge = await challengeMapper.FindChallengeByIdAsync(challengeId);
        if (challenge is null)
        {
            return false;
        }

        if (challenge.ExpiresAt < DateTimeOffset.UtcNow)
        {
            await challengeMapper.UpdateChallengeStatusAsync(challengeId, ChallengeStatus.EXPIRED);
            return false;
        }

        if (challenge.Status != ChallengeStatus.PENDING)
        {
            return false;
        }

<<<<<<< HEAD
        // the challenge has to be the exact one minted for this user/transaction/purpose (SFR-4.5),
        // otherwise a challenge for one action could be replayed to approve another
        if ((expectedUserId is { } uid && challenge.UserId != uid)
            || (expectedTransactionId is { } tid && challenge.TransactionId != tid)
            || (expectedPurpose is { } purpose && challenge.Purpose != purpose))
        {
            await challengeMapper.UpdateChallengeStatusAsync(challengeId, ChallengeStatus.FAILED);
            return false;
        }

        // FR-4.4: approval needs password + TOTP, not TOTP alone
        var credentials = await credentialMapper.FindCredentialByUserIdAsync(challenge.UserId);
        if (credentials is null || string.IsNullOrEmpty(password) || !BCrypt.Net.BCrypt.Verify(password, credentials.PasswordHash))
        {
            await challengeMapper.UpdateChallengeStatusAsync(challengeId, ChallengeStatus.FAILED);
            return false;
        }

        var verified = await authenticationControl.VerifyTotpAsync(challenge.UserId, authenticatorCode);
        if (!verified)
        {
            await challengeMapper.UpdateChallengeStatusAsync(challengeId, ChallengeStatus.FAILED);
=======
        var verified = await authenticationControl.VerifyTotpAsync(challenge.UserId, authenticatorCode);
        if (!verified)
        {
>>>>>>> origin/dev
            return false;
        }

        await challengeMapper.UpdateChallengeStatusAsync(challengeId, ChallengeStatus.VERIFIED);
        return true;
    }
}
