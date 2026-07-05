using System;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Entities.App;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace AegisVault.Api.Services.App
{
    public class UserSessionControl
    {
        private readonly ISessionMapper _sessionMapper;
        private readonly IConfiguration _configuration;

        public UserSessionControl(ISessionMapper sessionMapper, IConfiguration configuration)
        {
            _sessionMapper = sessionMapper;
            _configuration = configuration;
        }

        // UML: CreateUserSession()
        public async Task<string> CreateUserSessionAsync(Guid userId, UserRole role, ClientType clientType, IPAddress? ipAddress, string? userAgent)
        {
            var jti = Guid.NewGuid().ToString();
            var issuedAt = DateTimeOffset.UtcNow;
            var expiresAt = issuedAt.AddHours(2);

            var jwt = IssueJwt(userId, role, jti, issuedAt, expiresAt, stage: null);
            var tokenHash = HashToken(jwt);

            await PersistSessionAsync(userId, jti, tokenHash, clientType, ipAddress, userAgent, issuedAt, expiresAt);

            return jwt;
        }

        // Password-only success mints a short-lived JWT with stage=pending. The JWT bearer
        // middleware rejects any token with stage=pending on protected routes, so this can
        // only be used to complete the TOTP step in POST /verify-totp.
        public async Task<string> CreatePendingAuthAsync(Guid userId, ClientType clientType, IPAddress? ipAddress, string? userAgent)
        {
            var jti = Guid.NewGuid().ToString();
            var issuedAt = DateTimeOffset.UtcNow;
            var expiresAt = issuedAt.AddMinutes(5);

            var jwt = IssueJwt(userId, role: null, jti, issuedAt, expiresAt, stage: "pending");
            var tokenHash = HashToken(jwt);

            await PersistSessionAsync(userId, jti, tokenHash, clientType, ipAddress, userAgent, issuedAt, expiresAt);

            return jwt;
        }

        // Validate a pending-auth JWT and pull out the userId + jti. Returns null on any failure —
        // signature mismatch, expiry, wrong stage, missing claims. Does not touch the DB.
        public (Guid userId, string jti)? ValidatePendingToken(string token)
        {
            var signingKey = _configuration["Jwt:SigningKey"]
                ?? throw new InvalidOperationException("Jwt:SigningKey is not configured.");
            var handler = new JwtSecurityTokenHandler();
            var validationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                ValidIssuer = _configuration["Jwt:Issuer"] ?? "AegisVault",
                ValidAudience = _configuration["Jwt:Audience"] ?? "AegisVault",
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
                NameClaimType = ClaimTypes.NameIdentifier,
                RoleClaimType = ClaimTypes.Role,
            };

            try
            {
                var principal = handler.ValidateToken(token, validationParameters, out _);
                var stage = principal.FindFirst("stage")?.Value;
                if (stage != "pending") return null;
                var jti = principal.FindFirst(JwtRegisteredClaimNames.Jti)?.Value;
                var sub = principal.FindFirst(JwtRegisteredClaimNames.Sub)?.Value
                    ?? principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(jti) || !Guid.TryParse(sub, out var userId)) return null;
                return (userId, jti);
            }
            catch
            {
                return null;
            }
        }

        // Revoke by jti (from the JWT sub-claim path — used by logout).
        public async Task<bool> RevokeSessionByJwtIdAsync(string jwtId)
        {
            var session = await _sessionMapper.FindByJwtIdAsync(jwtId);
            if (session is null) return false;
            return await _sessionMapper.DeleteAsync(session.SessionId);
        }

        private async Task PersistSessionAsync(Guid userId, string jti, string tokenHash, ClientType clientType, IPAddress? ipAddress, string? userAgent, DateTimeOffset issuedAt, DateTimeOffset expiresAt)
        {
            var session = new UserSession
            {
                SessionId = Guid.NewGuid(),
                UserId = userId,
                JwtId = jti,
                TokenHash = tokenHash,
                ClientType = clientType,
                IpAddress = ipAddress,
                UserAgent = userAgent,
                IssuedAt = issuedAt,
                ExpiresAt = expiresAt,
                RevokedAt = null,
                LastReauthAt = null
            };

            bool inserted = await _sessionMapper.InsertAsync(session);
            if (!inserted)
            {
                throw new InvalidOperationException("Failed to create user session.");
            }
        }

        private string IssueJwt(Guid userId, UserRole? role, string jti, DateTimeOffset issuedAt, DateTimeOffset expiresAt, string? stage)
        {
            var signingKey = _configuration["Jwt:SigningKey"]
                ?? throw new InvalidOperationException("Jwt:SigningKey is not configured.");
            var issuer = _configuration["Jwt:Issuer"] ?? "AegisVault";
            var audience = _configuration["Jwt:Audience"] ?? "AegisVault";

            var creds = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
                SecurityAlgorithms.HmacSha256);

            var claims = new List<Claim>
            {
                new Claim(JwtRegisteredClaimNames.Sub, userId.ToString()),
                new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                new Claim(JwtRegisteredClaimNames.Jti, jti),
                new Claim(JwtRegisteredClaimNames.Iat, issuedAt.ToUnixTimeSeconds().ToString(), ClaimValueTypes.Integer64),
            };
            if (role is not null) claims.Add(new Claim(ClaimTypes.Role, role.Value.ToString()));
            if (stage is not null) claims.Add(new Claim("stage", stage));

            var token = new JwtSecurityToken(
                issuer: issuer,
                audience: audience,
                claims: claims,
                notBefore: issuedAt.UtcDateTime,
                expires: expiresAt.UtcDateTime,
                signingCredentials: creds);

            return new JwtSecurityTokenHandler().WriteToken(token);
        }

        // Hash the JWT before persisting so a stolen DB row alone isn't a usable token.
        private static string HashToken(string token)
        {
            using var sha256 = SHA256.Create();
            byte[] hashedBytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(token));
            return Convert.ToBase64String(hashedBytes);
        }
    }
}
