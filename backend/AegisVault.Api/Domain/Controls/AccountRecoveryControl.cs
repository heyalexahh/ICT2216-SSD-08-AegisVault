using System;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Entities.App;
using BCrypt.Net;

namespace AegisVault.Api.Services.App
{
    public class AccountRecoveryControl
    {
        private readonly IAccountRecoveryMapper _recoveryMapper;
        private readonly IUserAccountMapper _userAccountMapper;
        private readonly IUserCredentialMapper _credentialMapper;
        // private readonly IEmailService _emailService; // Placeholder
        // private readonly IAuditLog _auditLog; // To be injected later

        public AccountRecoveryControl(
            IAccountRecoveryMapper recoveryMapper,
            IUserAccountMapper userAccountMapper,
            IUserCredentialMapper credentialMapper
            // IEmailService emailService /*, IAuditLog auditLog */
            )
        {
            _recoveryMapper = recoveryMapper;
            _userAccountMapper = userAccountMapper;
            _credentialMapper = credentialMapper;
            // _emailService = emailService;
            // _auditLog = auditLog;
        }

        // 1. Initiate a password reset
        public async Task<string> InitiatePasswordResetAsync(string email)
        {
            var user = await _userAccountMapper.FindByUsernameAsync(email);
            if (user == null)
            {
                // Security best practice: Do NOT reveal if the user exists.
                return "If your account exists, a recovery code has been sent to your email.";
            }

            // Generate a 6-digit secure numeric/alpha code
            string rawCode = GenerateSecureToken(6);
            string codeHash = HashToken(rawCode);

            var recoveryCode = new RecoveryCode
            {
                RecoveryCodeId = Guid.NewGuid(),
                UserId = user.UserId,
                CodeType = RecoveryCodeType.EMAIL_OTP,
                CodeHash = codeHash,
                CreatedAt = DateTimeOffset.UtcNow,
                ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(15),
                ConsumedAt = null
            };

            await _recoveryMapper.InsertRecoveryCodeAsync(recoveryCode);
            
            // 👇 HERE IS YOUR EMAIL PLACEHOLDER. You will implement the actual EmailService later.
            // await _emailService.SendPasswordResetCodeAsync(email, rawCode);
            
            // await _auditLog.LogPasswordResetRequestedAsync(user.UserId, email);

            // Return rawCode for API testing purposes. In production, you can remove this.
            return rawCode; 
        }

        // 2. Verify a reset code
        public async Task<bool> VerifyResetCodeAsync(string code)
        {
            string codeHash = HashToken(code);
            var record = await _recoveryMapper.FindRecoveryCodeAsync(codeHash);

            if (record == null) return false;
            if (record.ExpiresAt < DateTimeOffset.UtcNow) return false; // Expired
            if (record.ConsumedAt != null) return false; // Already used

            return true;
        }

        // 3. Reset the password directly without the old password
        public async Task<bool> ResetPasswordAsync(string email, string code, string newPassword)
        {
            var user = await _userAccountMapper.FindByUsernameAsync(email);
            if (user == null) return false;

            string codeHash = HashToken(code);
            var record = await _recoveryMapper.FindRecoveryCodeAsync(codeHash);

            if (record == null || record.UserId != user.UserId) return false;
            if (record.ExpiresAt < DateTimeOffset.UtcNow) return false;
            if (record.ConsumedAt != null) return false;

            // 4. Directly update the password using UserCredentialMapper
            string newPasswordHash = BCrypt.Net.BCrypt.HashPassword(newPassword);
            await _credentialMapper.UpdatePasswordHashAsync(user.UserId, newPasswordHash);

            // 5. Consume the code so it cannot be reused
            await _recoveryMapper.UpdateRecoveryCodeStatusAsync(record.RecoveryCodeId, true);
            
            // await _auditLog.LogPasswordResetCompletedAsync(user.UserId);
            return true;
        }

        // Helper: Generates a secure token
        private static string GenerateSecureToken(int length = 32)
        {
            var randomBytes = new byte[length];
            using var rng = RandomNumberGenerator.Create();
            rng.GetBytes(randomBytes);
            return Convert.ToBase64String(randomBytes)
                .Replace("+", "-")
                .Replace("/", "_")
                .Replace("=", "")[..length];
        }

        // Helper: Hash token
        private static string HashToken(string token)
        {
            using var sha256 = SHA256.Create();
            byte[] hashedBytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(token));
            return Convert.ToBase64String(hashedBytes);
        }
    }
}