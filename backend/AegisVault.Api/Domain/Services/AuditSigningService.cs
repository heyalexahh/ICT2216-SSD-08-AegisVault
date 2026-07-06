using System.Text;
using NSec.Cryptography;

namespace AegisVault.Api.Domain.Services;

public sealed class AuditSigningService : iAuditSigningService
{
    private static readonly SignatureAlgorithm Algorithm = SignatureAlgorithm.Ed25519;
    private static readonly byte[] DevelopmentPrivateKey =
    [
        0x43, 0x6f, 0x64, 0x65, 0x78, 0x2d, 0x41, 0x65,
        0x67, 0x69, 0x73, 0x56, 0x61, 0x75, 0x6c, 0x74,
        0x2d, 0x41, 0x75, 0x64, 0x69, 0x74, 0x2d, 0x44,
        0x65, 0x76, 0x2d, 0x4b, 0x65, 0x79, 0x21, 0x31
    ];

    private readonly Key signingKey;
    private readonly PublicKey verificationKey;

    public AuditSigningService(IConfiguration configuration, iSecretProtector? secretProtector = null)
    {
        SigningKeyId = configuration["AuditSigning:SigningKeyId"] ?? "DEV-AUDIT-SEED-KEY-2026-001";
        // FSR-1.3 / NFSR-5.2: the Ed25519 private key is stored AES-256-GCM-encrypted
        // (AuditSigning:PrivateKeyEncrypted). Plaintext base64 and the dev key remain as fallbacks.
        byte[]? privateKeyBytes = null;
        var encrypted = configuration["AuditSigning:PrivateKeyEncrypted"];
        if (!string.IsNullOrWhiteSpace(encrypted) && secretProtector is not null)
        {
            privateKeyBytes = TryDecodeBase64(secretProtector.Unprotect(encrypted));
        }
        privateKeyBytes ??= TryDecodeBase64(configuration["AuditSigning:PrivateKeyBase64"]) ?? DevelopmentPrivateKey;
        signingKey = Key.Import(
            Algorithm,
            privateKeyBytes,
            KeyBlobFormat.RawPrivateKey,
            new KeyCreationParameters { ExportPolicy = KeyExportPolicies.AllowPlaintextExport });

        var publicKeyBytes = TryDecodeBase64(configuration["AuditSigning:PublicKeyBase64"])
            ?? signingKey.PublicKey.Export(KeyBlobFormat.RawPublicKey);
        verificationKey = PublicKey.Import(Algorithm, publicKeyBytes, KeyBlobFormat.RawPublicKey);
    }

    public string SigningKeyId { get; }

    public byte[] Sign(string entryHash)
    {
        return Algorithm.Sign(signingKey, Encoding.UTF8.GetBytes(entryHash));
    }

    public bool Verify(string entryHash, byte[] signature, string signingKeyId)
    {
        if (!string.Equals(signingKeyId, SigningKeyId, StringComparison.Ordinal)) return false;
        return Algorithm.Verify(verificationKey, Encoding.UTF8.GetBytes(entryHash), signature);
    }

    private static byte[]? TryDecodeBase64(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        try { return Convert.FromBase64String(value); }
        catch { return null; }
    }
}
