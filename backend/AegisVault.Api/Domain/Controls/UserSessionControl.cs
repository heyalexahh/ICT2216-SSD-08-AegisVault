using System;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Api.Services.App
{
    public class UserSessionControl
    {
        private readonly ISessionMapper _sessionMapper;

        public UserSessionControl(ISessionMapper sessionMapper)
        {
            _sessionMapper = sessionMapper;
        }

        // UML: CreateUserSession()
        public async Task<string> CreateUserSessionAsync(Guid userId, ClientType clientType, IPAddress? ipAddress, string? userAgent)
        {
            string rawToken = GenerateSecureToken();
            string tokenHash = HashToken(rawToken);

            var session = new UserSession
            {
                SessionId = Guid.NewGuid(),
                UserId = userId,
                JwtId = Guid.NewGuid().ToString(),
                TokenHash = tokenHash,
                ClientType = clientType,
                IpAddress = ipAddress,
                UserAgent = userAgent,
                IssuedAt = DateTimeOffset.UtcNow,
                ExpiresAt = DateTimeOffset.UtcNow.AddHours(2), // Example: 2 hour expiry
                RevokedAt = null,
                LastReauthAt = null
            };

            bool inserted = await _sessionMapper.InsertAsync(session);
            if (!inserted)
            {
                throw new InvalidOperationException("Failed to create user session.");
            }

            return rawToken; // Return the raw JWT to the frontend
        }

        // Validate a token using the UML's FindByToken()
        public async Task<UserSession?> ValidateSessionAsync(string rawToken)
        {
            string tokenHash = HashToken(rawToken);
            var session = await _sessionMapper.FindByTokenAsync(tokenHash);

            if (session == null) return null;                           // Doesn't exist
            if (session.RevokedAt != null) return null;                 // Soft-deleted
            if (session.ExpiresAt < DateTimeOffset.UtcNow) return null; // Expired

            return session;
        }

        // Logout / Revoke using the UML's Delete(sessionId)
        public async Task<bool> RevokeSessionAsync(Guid sessionId)
        {
            return await _sessionMapper.DeleteAsync(sessionId);
        }

        // Helper: Generate a cryptographically secure random token string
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