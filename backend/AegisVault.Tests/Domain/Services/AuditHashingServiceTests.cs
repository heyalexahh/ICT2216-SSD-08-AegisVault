using AegisVault.Api.Domain.Services;
using Xunit;

namespace AegisVault.Tests.Domain.Services;

// NFSR-5.4: audit entries are chained with SHA-256. The hashing primitive must be a
// deterministic, standard SHA-256 rendered as lowercase hex.
public class AuditHashingServiceTests
{
    private readonly AuditHashingService _hashing = new();

    [Fact]
    public void Sha256HexMatchesKnownAnswerForEmptyString()
    {
        // NIST/RFC known-answer vector for SHA-256("").
        Assert.Equal(
            "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855",
            _hashing.Sha256Hex(string.Empty));
    }

    [Fact]
    public void Sha256HexMatchesKnownAnswerForAbc()
    {
        Assert.Equal(
            "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad",
            _hashing.Sha256Hex("abc"));
    }

    [Fact]
    public void Sha256HexIsDeterministic()
    {
        Assert.Equal(_hashing.Sha256Hex("audit-entry-v1|payload"), _hashing.Sha256Hex("audit-entry-v1|payload"));
    }

    [Fact]
    public void Sha256HexIsLowercaseAnd64HexChars()
    {
        var hash = _hashing.Sha256Hex("anything");

        Assert.Equal(64, hash.Length);
        Assert.Equal(hash.ToLowerInvariant(), hash);
        Assert.All(hash, c => Assert.Contains(c, "0123456789abcdef"));
    }

    [Fact]
    public void Sha256HexIsSensitiveToInput()
    {
        Assert.NotEqual(_hashing.Sha256Hex("value-a"), _hashing.Sha256Hex("value-b"));
    }
}
