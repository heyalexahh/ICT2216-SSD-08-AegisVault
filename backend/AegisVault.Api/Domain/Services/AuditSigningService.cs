using System.Security.Cryptography;
using System.Text;

namespace AegisVault.Api.Domain.Services;

public sealed class AuditSigningService : IAuditSigningService
{
    private readonly byte[] secret;

    public AuditSigningService(IConfiguration configuration)
    {
        SigningKeyId = configuration["AuditSigning:SigningKeyId"] ?? "DEV-AUDIT-SEED-KEY-2026-001";
        var configuredSecret = configuration["AuditSigning:PrivateKeyBase64"] ?? configuration["AuditSigning:PublicKeyBase64"];
        secret = TryDecodeBase64(configuredSecret) ?? Encoding.UTF8.GetBytes(configuration["AuditSigning:DevelopmentSecret"] ?? "aegisvault-dev-audit-signing-secret");
    }

    public string SigningKeyId { get; }

    public byte[] Sign(string entryHash)
    {
        return HMACSHA256.HashData(secret, Encoding.UTF8.GetBytes(entryHash));
    }

    public bool Verify(string entryHash, byte[] signature, string signingKeyId)
    {
        if (!string.Equals(signingKeyId, SigningKeyId, StringComparison.Ordinal)) return false;
        return CryptographicOperations.FixedTimeEquals(Sign(entryHash), signature);
    }

    private static byte[]? TryDecodeBase64(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        try { return Convert.FromBase64String(value); }
        catch { return null; }
    }
}
