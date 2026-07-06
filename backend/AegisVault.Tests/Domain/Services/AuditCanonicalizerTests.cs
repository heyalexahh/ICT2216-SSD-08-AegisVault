using AegisVault.Api.Domain.Entities.Audit;
using AegisVault.Api.Domain.Services;
using Xunit;

namespace AegisVault.Tests.Domain.Services;

// FSR-6.3 / NFSR-5.4: entries are hashed and chained. Canonicalization must be deterministic and
// order-independent so the same logical event always produces the same bytes to hash and sign.
public class AuditCanonicalizerTests
{
    private readonly AuditCanonicalizer _canonicalizer = new();

    [Fact]
    public void PayloadIsIndependentOfMetadataInsertionOrder()
    {
        var forward = _canonicalizer.Payload(new Dictionary<string, string?>
        {
            ["alpha"] = "1",
            ["beta"] = "2",
            ["gamma"] = "3",
        });

        var reversed = _canonicalizer.Payload(new Dictionary<string, string?>
        {
            ["gamma"] = "3",
            ["beta"] = "2",
            ["alpha"] = "1",
        });

        Assert.Equal(forward, reversed);
    }

    [Fact]
    public void PayloadIsVersionPrefixedAndSortsKeysOrdinally()
    {
        var payload = _canonicalizer.Payload(new Dictionary<string, string?>
        {
            ["b"] = "2",
            ["a"] = "1",
        });

        Assert.StartsWith("audit-payload-v1|", payload);
        Assert.True(payload.IndexOf("\"a\"") < payload.IndexOf("\"b\""));
    }

    [Fact]
    public void PayloadDropsNullAndWhitespaceValues()
    {
        var withEmpties = _canonicalizer.Payload(new Dictionary<string, string?>
        {
            ["keep"] = "value",
            ["nullValue"] = null,
            ["blank"] = "   ",
        });

        var onlyKept = _canonicalizer.Payload(new Dictionary<string, string?>
        {
            ["keep"] = "value",
        });

        Assert.Equal(onlyKept, withEmpties);
        Assert.DoesNotContain("nullValue", withEmpties);
        Assert.DoesNotContain("blank", withEmpties);
    }

    [Fact]
    public void EntryIsDeterministicForIdenticalInputs()
    {
        Assert.Equal(SampleEntry(), SampleEntry());
    }

    [Fact]
    public void EntryNormalisesTimestampToUtc()
    {
        var actorId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var utc = new DateTimeOffset(2026, 7, 6, 12, 0, 0, TimeSpan.Zero);
        var offset = utc.ToOffset(TimeSpan.FromHours(8));

        var fromUtc = _canonicalizer.Entry(1, actorId, "USER", AuditEventType.LOGIN_SUCCESS, AuditSeverity.LOW,
            null, null, "summary", null, null, null, utc, null);
        var fromOffset = _canonicalizer.Entry(1, actorId, "USER", AuditEventType.LOGIN_SUCCESS, AuditSeverity.LOW,
            null, null, "summary", null, null, null, offset, null);

        // Same instant expressed in a different offset must canonicalize identically.
        Assert.Equal(fromUtc, fromOffset);
    }

    [Fact]
    public void EntryChangesWhenAnyFieldChanges()
    {
        var baseline = SampleEntry();
        var actorId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var ts = new DateTimeOffset(2026, 7, 6, 12, 0, 0, TimeSpan.Zero);

        var differentSeq = _canonicalizer.Entry(2, actorId, "USER", AuditEventType.LOGIN_SUCCESS, AuditSeverity.LOW,
            null, null, "summary", null, null, null, ts, null);
        var differentPrevHash = _canonicalizer.Entry(1, actorId, "USER", AuditEventType.LOGIN_SUCCESS, AuditSeverity.LOW,
            null, null, "summary", null, null, null, ts, "prev-hash");

        Assert.NotEqual(baseline, differentSeq);
        Assert.NotEqual(baseline, differentPrevHash);
    }

    private string SampleEntry()
    {
        var actorId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var ts = new DateTimeOffset(2026, 7, 6, 12, 0, 0, TimeSpan.Zero);
        return _canonicalizer.Entry(1, actorId, "USER", AuditEventType.LOGIN_SUCCESS, AuditSeverity.LOW,
            null, null, "summary", null, null, null, ts, null);
    }
}
