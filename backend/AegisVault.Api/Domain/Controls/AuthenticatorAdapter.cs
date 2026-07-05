using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Entities.App;
using AegisVault.Api.Domain.Interfaces;

namespace AegisVault.Api.Services.App;

public class AuthenticatorAdapter : iReauthentication
{
    private readonly ReauthenticationControl reauthenticationControl;
    private readonly IReauthenticationChallengesMapper challengeMapper;
    private readonly AuthenticationControl authenticationControl;

    public AuthenticatorAdapter(
        ReauthenticationControl reauthenticationControl,
        IReauthenticationChallengesMapper challengeMapper,
        AuthenticationControl authenticationControl)
    {
        this.reauthenticationControl = reauthenticationControl;
        this.challengeMapper = challengeMapper;
        this.authenticationControl = authenticationControl;
    }

    public Task<ReauthenticationChallenge> InitiateChallengeAsync(
        Guid userId,
        ReauthPurpose purpose,
        Guid? transactionId = null)
    {
        return reauthenticationControl.InitiateChallengeAsync(userId, purpose, transactionId);
    }

    public async Task<bool> VerifyAndConsumeChallengeAsync(Guid challengeId, string authenticatorCode)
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

        var verified = await authenticationControl.VerifyTotpAsync(challenge.UserId, authenticatorCode);
        if (!verified)
        {
            return false;
        }

        await challengeMapper.UpdateChallengeStatusAsync(challengeId, ChallengeStatus.VERIFIED);
        return true;
    }
}
