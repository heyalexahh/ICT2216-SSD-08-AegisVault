using System;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Api.Services.App
{
    // Implementation of the IReauthentication interface
    public class ReauthenticationControl
    {
        private readonly IReauthenticationChallengesMapper _challengeMapper;
        // private readonly IAuditLog _auditLog; // Will be injected later

        public ReauthenticationControl(IReauthenticationChallengesMapper challengeMapper /*, IAuditLog auditLog */)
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
            // Generate a secure random token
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
                ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(10), // 10 minute expiry window
                ConsumedAt = null
            };

            await _challengeMapper.InsertChallengeAsync(challenge);
            
            // NOTE: In a real API, you would return the rawToken to the client in a 
            // secure manner (e.g., email, SMS, or frontend prompt), NOT just in the DB.
            // We store the rawToken in the entity object just so the controller can return it.
            challenge.ChallengeTokenHash = rawToken; 

            // await _auditLog.LogReauthInitiatedAsync(userId, purpose);
            return challenge;
        }

        // 2. Verifies the token and consumes the challenge immediately (UML: Verify)
        public async Task<bool> VerifyAndConsumeChallengeAsync(Guid challengeId, string token)
        {
            var challenge = await _challengeMapper.FindChallengeByIdAsync(challengeId);
            if (challenge == null) return false;

            // Check if expired
            if (challenge.ExpiresAt < DateTimeOffset.UtcNow)
            {
                await _challengeMapper.UpdateChallengeStatusAsync(challengeId, ChallengeStatus.EXPIRED);
                // await _auditLog.LogReauthFailedAsync(challengeId, "Token expired");
                return false;
            }

            // Check if already consumed
            if (challenge.Status != ChallengeStatus.PENDING)
            {
                return false;
            }

            // Verify the token hash
            string submittedTokenHash = HashToken(token);
            if (submittedTokenHash != challenge.ChallengeTokenHash)
            {
                await _challengeMapper.UpdateChallengeStatusAsync(challengeId, ChallengeStatus.FAILED);
                // await _auditLog.LogReauthFailedAsync(challengeId, "Invalid token");
                return false;
            }

            // Success! Update status to Consumed
            await _challengeMapper.UpdateChallengeStatusAsync(challengeId, ChallengeStatus.VERIFIED);
            // await _auditLog.LogReauthSuccessAsync(challengeId); (need to check auditlog)
            return true;
        }

        // Helper: Generate a cryptographically secure random token string (URL-safe)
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

        // Helper: Hash the token using SHA256 (Prevents storing raw tokens in DB)
        private static string HashToken(string token)
        {
            using var sha256 = SHA256.Create();
            byte[] hashedBytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(token));
            return Convert.ToBase64String(hashedBytes);
        }
    }
}
