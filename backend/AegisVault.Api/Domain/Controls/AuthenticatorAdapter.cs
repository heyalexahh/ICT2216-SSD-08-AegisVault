using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Entities.App;
using AegisVault.Api.Domain.Interfaces;

namespace AegisVault.Api.Services.App;

public class AuthenticatorAdapter : iReauthentication
{
    private readonly ReauthenticationControl reauthenticationControl;
    private readonly iReauthenticationChallengesMapper challengeMapper;
    private readonly AuthenticationControl authenticationControl;
    private readonly iUserCredentialMapper credentialMapper;

    public AuthenticatorAdapter(
        ReauthenticationControl reauthenticationControl,
        iReauthenticationChallengesMapper challengeMapper,
        AuthenticationControl authenticationControl,
        iUserCredentialMapper credentialMapper)
    {
        this.reauthenticationControl = reauthenticationControl;
        this.challengeMapper = challengeMapper;
        this.authenticationControl = authenticationControl;
        this.credentialMapper = credentialMapper;
    }

    public Task<ReauthenticationChallenge> InitiateChallengeAsync(
        Guid userId,
        ReauthPurpose purpose,
        Guid? transactionId = null)
    {
        return reauthenticationControl.InitiateChallengeAsync(userId, purpose, transactionId);
    }

    public async Task<bool> VerifyAndConsumeChallengeAsync(Guid challengeId, string password, string authenticatorCode)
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
            return false;
        }

        await challengeMapper.UpdateChallengeStatusAsync(challengeId, ChallengeStatus.VERIFIED);
        return true;
    }
}
