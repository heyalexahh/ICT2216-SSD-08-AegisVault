using System.Security.Cryptography;
using AegisVault.Api.Domain.Services;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace AegisVault.Tests.Domain.Services;

// FSR-1.3 / NFSR-5.2: TOTP secrets and audit signing keys are protected at rest with AES-256-GCM.
public class AesGcmSecretProtectorTests
{
    private static readonly byte[] MasterKey =
    [
        0x00, 0x01, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07,
        0x08, 0x09, 0x0a, 0x0b, 0x0c, 0x0d, 0x0e, 0x0f,
        0x10, 0x11, 0x12, 0x13, 0x14, 0x15, 0x16, 0x17,
        0x18, 0x19, 0x1a, 0x1b, 0x1c, 0x1d, 0x1e, 0x1f,
    ];

    private static AesGcmSecretProtector CreateWithMasterKey()
        => new(BuildConfig(new Dictionary<string, string?>
        {
            ["Crypto:MasterKeyBase64"] = Convert.ToBase64String(MasterKey),
        }));

    private static IConfiguration BuildConfig(Dictionary<string, string?> values)
        => new ConfigurationBuilder().AddInMemoryCollection(values).Build();

    [Fact]
    public void ProtectThenUnprotectRoundTripsPlaintext()
    {
        var protector = CreateWithMasterKey();
        const string secret = "JBSWY3DPEHPK3PXP-totp-shared-secret";

        var protectedValue = protector.Protect(secret);

        Assert.NotEqual(secret, protectedValue);
        Assert.Equal(secret, protector.Unprotect(protectedValue));
    }

    [Fact]
    public void ProtectUsesFreshNonceSoCiphertextDiffersEachCall()
    {
        var protector = CreateWithMasterKey();

        var first = protector.Protect("same-plaintext");
        var second = protector.Protect("same-plaintext");

        // Random nonce per call means identical plaintext must not yield identical envelopes.
        Assert.NotEqual(first, second);
        Assert.Equal("same-plaintext", protector.Unprotect(first));
        Assert.Equal("same-plaintext", protector.Unprotect(second));
    }

    [Fact]
    public void UnprotectRejectsTamperedCiphertext()
    {
        var protector = CreateWithMasterKey();
        var envelope = Convert.FromBase64String(protector.Protect("integrity-protected"));

        // Flip a bit in the ciphertext body (after version[1] + nonce[12] + tag[16]).
        envelope[^1] ^= 0xFF;
        var tampered = Convert.ToBase64String(envelope);

        // AesGcm surfaces an AuthenticationTagMismatchException, a CryptographicException subtype.
        Assert.ThrowsAny<CryptographicException>(() => protector.Unprotect(tampered));
    }

    [Fact]
    public void UnprotectRejectsMalformedEnvelope()
    {
        var protector = CreateWithMasterKey();

        // A version byte the protector never emits.
        var badVersion = Convert.ToBase64String(new byte[1 + 12 + 16 + 4]);
        Assert.Throws<CryptographicException>(() => protector.Unprotect(badVersion));

        // Too short to even contain header fields.
        var tooShort = Convert.ToBase64String(new byte[] { 1, 2, 3 });
        Assert.Throws<CryptographicException>(() => protector.Unprotect(tooShort));
    }

    [Fact]
    public void ConstructorRejectsMasterKeyThatIsNot32Bytes()
    {
        var config = BuildConfig(new Dictionary<string, string?>
        {
            ["Crypto:MasterKeyBase64"] = Convert.ToBase64String(new byte[16]),
        });

        Assert.Throws<InvalidOperationException>(() => new AesGcmSecretProtector(config));
    }

    [Fact]
    public void UsesFixedLocalKeyInDevelopmentWhenNoMasterKeyConfigured()
    {
        // dev fallback is a fixed local key, not derived from Jwt:SigningKey, so the two secrets
        // stay separate. round-trip should still work with no key configured.
        var dev = new StubHostEnvironment("Development");
        var protector = new AesGcmSecretProtector(BuildConfig(new Dictionary<string, string?>()), dev);

        Assert.Equal("secret", protector.Unprotect(protector.Protect("secret")));
    }

    [Fact]
    public void ConstructorThrowsWhenNoMasterKeyOutsideDevelopment()
    {
        // outside Development there's no fallback - a missing master key must fail, not improvise one
        var prod = new StubHostEnvironment("Production");

        Assert.Throws<InvalidOperationException>(
            () => new AesGcmSecretProtector(BuildConfig(new Dictionary<string, string?>()), prod));
    }

    // tiny IHostEnvironment stub so we can drive the dev-vs-prod branch
    private sealed class StubHostEnvironment : Microsoft.Extensions.Hosting.IHostEnvironment
    {
        public StubHostEnvironment(string environmentName) => EnvironmentName = environmentName;
        public string EnvironmentName { get; set; }
        public string ApplicationName { get; set; } = "AegisVault.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; }
            = new Microsoft.Extensions.FileProviders.NullFileProvider();
    }
}
