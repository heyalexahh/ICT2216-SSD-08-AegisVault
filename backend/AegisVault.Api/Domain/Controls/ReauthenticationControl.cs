using System;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Api.Services.App
{
    public class ReauthenticationControl
    {
        private readonly iReauthenticationChallengesMapper _challengeMapper;
        // private readonly IAuditLog _auditLog; // Will be injected later

        public ReauthenticationControl(iReauthenticationChallengesMapper challengeMapper /*, IAuditLog auditLog */)
        {
            _challengeMapper = challengeMapper;
            // _auditLog = auditLog;
        }

        public Task<ReauthenticationChallenge> CreateChallengeAsync(
            Guid userId,
            Guid? transactionId,
            ReauthPurpose purpose,
            CancellationToken cancellationToken)
        {
            return InitiateChallengeAsync(userId, purpose, transactionId);
        }

        // 1. Initiates a new reauthentication challenge (UML: Create/Manage)
        public async Task<ReauthenticationChallenge> InitiateChallengeAsync(Guid userId, ReauthPurpose purpose, Guid? transactionId = null)
        {
            string rawToken = GenerateSecureToken();
            string tokenHash = HashToken(rawToken);

            var challenge = new ReauthenticationChallenge
            {
                ReauthChallengeId = Guid.NewGuid(),
                UserId = userId,
                TransactionId = transactionId,
                ChallengeTokenHash = tokenHash,
                Purpose = purpose,
                Status = ChallengeStatus.PENDING,
                CreatedAt = DateTimeOffset.UtcNow,
                ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(5), // SFR-4.6 / NFSR-3.3: 5-minute expiry
                ConsumedAt = null
            };

            await _challengeMapper.InsertChallengeAsync(challenge);
            
            // stuff the raw token into the entity so the controller can return it, real flow would email/SMS it
            challenge.ChallengeTokenHash = rawToken; 

            // await _auditLog.LogReauthInitiatedAsync(userId, purpose);
            return challenge;
        }

        // 2. Verifies the token and consumes the challenge immediately (UML: Verify)
        public async Task<bool> VerifyAndConsumeChallengeAsync(Guid challengeId, string token)
        {
            var challenge = await _challengeMapper.FindChallengeByIdAsync(challengeId);
            if (challenge == null) return false;

            if (challenge.ExpiresAt < DateTimeOffset.UtcNow)
            {
                await _challengeMapper.UpdateChallengeStatusAsync(challengeId, ChallengeStatus.EXPIRED);
                // await _auditLog.LogReauthFailedAsync(challengeId, "Token expired");
                return false;
            }

            if (challenge.Status != ChallengeStatus.PENDING)
            {
                return false;
            }

            // SFR-1.7: constant-time compare so token verification doesn't leak via timing
            string submittedTokenHash = HashToken(token);
            var match = CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(submittedTokenHash),
                Encoding.UTF8.GetBytes(challenge.ChallengeTokenHash));
            if (!match)
            {
                await _challengeMapper.UpdateChallengeStatusAsync(challengeId, ChallengeStatus.FAILED);
                return false;
            }

            await _challengeMapper.UpdateChallengeStatusAsync(challengeId, ChallengeStatus.VERIFIED);
            // await _auditLog.LogReauthSuccessAsync(challengeId); (need to check auditlog)
            return true;
        }

        private static string GenerateSecureToken()
        {
            var randomBytes = new byte[32];
            using var rng = RandomNumberGenerator.Create();
            rng.GetBytes(randomBytes);
            return Convert.ToBase64String(randomBytes)
                .Replace("+", "-")
                .Replace("/", "_")
                .Replace("=", ""); // URL-safe base64
        }

        // sha256 so raw tokens never sit in the DB
        private static string HashToken(string token)
        {
            using var sha256 = SHA256.Create();
            byte[] hashedBytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(token));
            return Convert.ToBase64String(hashedBytes);
        }
    }
}
