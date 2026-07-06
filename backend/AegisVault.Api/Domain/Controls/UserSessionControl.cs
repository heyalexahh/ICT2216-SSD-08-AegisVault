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
        private readonly iSessionMapper _sessionMapper;
        private readonly IConfiguration _configuration;

        public UserSessionControl(iSessionMapper sessionMapper, IConfiguration configuration)
        {
            _sessionMapper = sessionMapper;
            _configuration = configuration;
        }

        // NFSR-3.1: 15-min idle timeout + 12-hour absolute cap
        private int IdleMinutes => ReadInt("Security:Session:IdleMinutes", 15);
        private int AbsoluteHours => ReadInt("Security:Session:AbsoluteHours", 12);

        private int ReadInt(string key, int fallback) =>
            int.TryParse(_configuration[key], out var v) && v > 0 ? v : fallback;

        // UML: CreateUserSession()
        public async Task<string> CreateUserSessionAsync(Guid userId, UserRole role, ClientType clientType, IPAddress? ipAddress, string? userAgent)
        {
            var jti = Guid.NewGuid().ToString();
            var issuedAt = DateTimeOffset.UtcNow;
            // DB row expiry is the sliding idle deadline; the JWT itself is valid up to the
            // absolute cap and every request slides the idle deadline forward (OnTokenValidated).
            var idleDeadline = issuedAt.AddMinutes(IdleMinutes);
            var absoluteDeadline = issuedAt.AddHours(AbsoluteHours);

<<<<<<< HEAD
            var jwt = IssueJwt(userId, role, jti, issuedAt, absoluteDeadline, stage: null);
            var tokenHash = HashToken(jwt);

            await PersistSessionAsync(userId, jti, tokenHash, clientType, ipAddress, userAgent, issuedAt, idleDeadline);
=======
            var jwt = IssueJwt(userId, role, jti, issuedAt, expiresAt, stage: null);
            var tokenHash = HashToken(jwt);

            await PersistSessionAsync(userId, jti, tokenHash, clientType, ipAddress, userAgent, issuedAt, expiresAt);
>>>>>>> origin/dev

            return jwt;
        }

<<<<<<< HEAD
        // password-only success mints a 5-min stage=pending JWT. middleware rejects it on
        // protected routes so it can only be used to finish the TOTP step
=======
        // Password-only success mints a short-lived JWT with stage=pending. The JWT bearer
        // middleware rejects any token with stage=pending on protected routes, so this can
        // only be used to complete the TOTP step in POST /verify-totp.
>>>>>>> origin/dev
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

<<<<<<< HEAD
        // returns null on any failure (bad signature, expiry, wrong stage, missing claims). no DB access
=======
        // Validate a pending-auth JWT and pull out the userId + jti. Returns null on any failure —
        // signature mismatch, expiry, wrong stage, missing claims. Does not touch the DB.
>>>>>>> origin/dev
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

<<<<<<< HEAD
        // revoke by jti, used by logout
=======
        // Revoke by jti (from the JWT sub-claim path — used by logout).
>>>>>>> origin/dev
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

        // hash the JWT before persisting so a stolen DB row isn't a usable token
        private static string HashToken(string token)
        {
            using var sha256 = SHA256.Create();
            byte[] hashedBytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(token));
            return Convert.ToBase64String(hashedBytes);
        }
    }
}
