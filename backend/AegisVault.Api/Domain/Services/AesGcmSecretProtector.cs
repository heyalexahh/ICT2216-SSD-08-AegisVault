using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Hosting;

namespace AegisVault.Api.Domain.Services;

// AES-256-GCM at rest for TOTP secrets etc. (FSR-1.3, NFSR-5.2).
// Envelope: version(1) | nonce(12) | tag(16) | ciphertext, base64-encoded.
// The key comes from Crypto:MasterKeyBase64 and is required in prod. In Development we fall back to
// a fixed local key so a dev box works with no config. We deliberately don't derive it from
// Jwt:SigningKey - keeping the two secrets separate means leaking one doesn't hand over the other.
public sealed class AesGcmSecretProtector : iSecretProtector
{
    private const byte Version = 1;
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private const int KeySize = 32;

    private readonly byte[] _key;

    public AesGcmSecretProtector(IConfiguration configuration, IHostEnvironment? environment = null)
    {
        var configured = configuration["Crypto:MasterKeyBase64"];
        if (!string.IsNullOrWhiteSpace(configured))
        {
            _key = Convert.FromBase64String(configured);
            if (_key.Length != KeySize)
            {
                throw new InvalidOperationException("Crypto:MasterKeyBase64 must decode to 32 bytes.");
            }
            return;
        }
        // no environment passed (unit tests) counts as dev, so the fallback key is allowed
        var isDevelopment = environment is null || environment.IsDevelopment();
        if (!isDevelopment)
        {
            throw new InvalidOperationException("Crypto:MasterKeyBase64 must be configured outside Development.");
        }
        _key = SHA256.HashData(Encoding.UTF8.GetBytes("AegisVault.SecretProtector.dev-only.v1"));
    }

    public string Protect(string plaintext)
    {
        var plain = Encoding.UTF8.GetBytes(plaintext);
        var nonce = RandomNumberGenerator.GetBytes(NonceSize);
        var cipher = new byte[plain.Length];
        var tag = new byte[TagSize];

        using var aes = new AesGcm(_key, TagSize);
        aes.Encrypt(nonce, plain, cipher, tag);

        var envelope = new byte[1 + NonceSize + TagSize + cipher.Length];
        envelope[0] = Version;
        Buffer.BlockCopy(nonce, 0, envelope, 1, NonceSize);
        Buffer.BlockCopy(tag, 0, envelope, 1 + NonceSize, TagSize);
        Buffer.BlockCopy(cipher, 0, envelope, 1 + NonceSize + TagSize, cipher.Length);
        return Convert.ToBase64String(envelope);
    }

    public string Unprotect(string protectedValue)
    {
        var envelope = Convert.FromBase64String(protectedValue);
        if (envelope.Length < 1 + NonceSize + TagSize || envelope[0] != Version)
        {
            throw new CryptographicException("Malformed protected value.");
        }

        var nonce = new byte[NonceSize];
        var tag = new byte[TagSize];
        var cipher = new byte[envelope.Length - 1 - NonceSize - TagSize];
        Buffer.BlockCopy(envelope, 1, nonce, 0, NonceSize);
        Buffer.BlockCopy(envelope, 1 + NonceSize, tag, 0, TagSize);
        Buffer.BlockCopy(envelope, 1 + NonceSize + TagSize, cipher, 0, cipher.Length);

        var plain = new byte[cipher.Length];
        using var aes = new AesGcm(_key, TagSize);
        aes.Decrypt(nonce, cipher, tag, plain);
        return Encoding.UTF8.GetString(plain);
    }
}
