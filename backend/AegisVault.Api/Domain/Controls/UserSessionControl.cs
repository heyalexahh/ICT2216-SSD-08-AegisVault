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

            var jwt = IssueJwt(userId, role, jti, issuedAt, expiresAt);
            var tokenHash = HashToken(jwt);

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

            return jwt;
        }

        // Revoke by jti (from the JWT sub-claim path — used by logout).
        public async Task<bool> RevokeSessionByJwtIdAsync(string jwtId)
        {
            var session = await _sessionMapper.FindByJwtIdAsync(jwtId);
            if (session is null) return false;
            return await _sessionMapper.DeleteAsync(session.SessionId);
        }

        private string IssueJwt(Guid userId, UserRole role, string jti, DateTimeOffset issuedAt, DateTimeOffset expiresAt)
        {
            var signingKey = _configuration["Jwt:SigningKey"]
                ?? throw new InvalidOperationException("Jwt:SigningKey is not configured.");
            var issuer = _configuration["Jwt:Issuer"] ?? "AegisVault";
            var audience = _configuration["Jwt:Audience"] ?? "AegisVault";

            var creds = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
                SecurityAlgorithms.HmacSha256);

            var claims = new[]
            {
                new Claim(JwtRegisteredClaimNames.Sub, userId.ToString()),
                new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                new Claim(ClaimTypes.Role, role.ToString()),
                new Claim(JwtRegisteredClaimNames.Jti, jti),
                new Claim(JwtRegisteredClaimNames.Iat, issuedAt.ToUnixTimeSeconds().ToString(), ClaimValueTypes.Integer64),
            };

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
