using AegisVault.Api.Domain.Controls;
using AegisVault.Api.Domain.Entities.Audit;
using Xunit;

namespace AegisVault.Tests.Domain.Controls;

public class AuditChainVerificationServiceTests
{
    private readonly AuditCanonicalizationService canonicalization = new();
    private readonly AuditChainVerificationService verifier;

    public AuditChainVerificationServiceTests()
    {
        verifier = new AuditChainVerificationService(canonicalization);
    }

    [Fact]
    public void ValidGeneratedChainReturnsValid()
    {
        var rows = CreateValidChain(3);

        var result = verifier.Verify(1, 3, "empty", rows, []);

        Assert.Equal(AuditVerificationResult.VALID, result.Result);
        Assert.Null(result.FailedSequenceNo);
    }

    [Fact]
    public void TamperedImmutableFieldReturnsInvalidHash()
    {
        var rows = CreateValidChain(3);
        rows[1].EventSummary = "Tampered after hash creation.";

        var result = verifier.Verify(1, 3, "empty", rows, []);

        Assert.Equal(AuditVerificationResult.INVALID_HASH, result.Result);
        Assert.Equal(2, result.FailedSequenceNo);
    }

    [Fact]
    public void TamperedPreviousHashReturnsBrokenPreviousHash()
    {
        var rows = CreateValidChain(3);
        rows[1].PreviousHash = new string('f', 64);

        var result = verifier.Verify(1, 3, "empty", rows, []);

        Assert.Equal(AuditVerificationResult.BROKEN_PREVIOUS_HASH, result.Result);
        Assert.Equal(2, result.FailedSequenceNo);
    }

    [Fact]
    public void MissingSequenceReturnsMissingSequence()
    {
        var rows = CreateValidChain(3);
        rows.RemoveAt(1);

        var result = verifier.Verify(1, 3, "empty", rows, []);

        Assert.Equal(AuditVerificationResult.MISSING_SEQUENCE, result.Result);
        Assert.Equal(2, result.FailedSequenceNo);
    }

    [Fact]
    public void InvalidSignatureReturnsInvalidSignature()
    {
        var rows = CreateValidChain(3);
        rows[1].Ed25519Signature[0] ^= 0xff;

        var result = verifier.Verify(1, 3, "empty", rows, []);

        Assert.Equal(AuditVerificationResult.INVALID_SIGNATURE, result.Result);
        Assert.Equal(2, result.FailedSequenceNo);
    }

    private List<AuditLog> CreateValidChain(int count)
    {
        var rows = new List<AuditLog>();
        string? previousHash = null;
        for (var index = 1; index <= count; index++)
        {
            var row = new AuditLog
            {
                AuditLogId = Guid.Parse($"aaaaaaaa-aaaa-aaaa-aaaa-{index.ToString().PadLeft(12, '0')}"),
                SequenceNo = index,
                ActorId = Guid.Parse("11111111-1111-1111-1111-111111111111"),
                ActorRole = "USER",
                EventSummary = $"Generated test audit event {index}.",
                EventType = AuditEventType.LOGIN_SUCCESS,
                Severity = AuditSeverity.LOW,
                TargetType = AuditTargetType.SESSION,
                TargetId = null,
                PayloadHash = new string(index.ToString()[0], 64),
                PreviousHash = previousHash,
                SigningKeyId = AuditCanonicalizationService.DevelopmentSigningKeyId,
                SourceIpHash = new string('a', 64),
                UserAgentHash = new string('b', 64),
                TimestampUtc = DateTimeOffset.Parse($"2026-06-01T00:0{index}:00Z"),
            };
            row.EntryHash = canonicalization.ComputeEntryHash(row);
            row.Ed25519Signature = canonicalization.ComputeDevelopmentSignature(row.EntryHash, row.SigningKeyId);
            previousHash = row.EntryHash;
            rows.Add(row);
        }

        return rows;
    }
}
