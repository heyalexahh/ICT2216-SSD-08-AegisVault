using AegisVault.Api.Data.Interfaces.Audit;
using AegisVault.Api.Domain.Controls;
using AegisVault.Api.Domain.Entities.Audit;
using AegisVault.Api.Domain.Services;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace AegisVault.Tests.Domain.Controls;

public class AuditCoreTests
{
    [Fact]
    public void Ed25519SignatureVerifiesAndRejectsTampering()
    {
        var signing = CreateSigningService();
        var entryHash = new string('a', 64);

        var signature = signing.Sign(entryHash);

        Assert.Equal(64, signature.Length);
        Assert.True(signing.Verify(entryHash, signature, signing.SigningKeyId));
        Assert.False(signing.Verify(new string('b', 64), signature, signing.SigningKeyId));
        Assert.False(signing.Verify(entryHash, signature, "WRONG-KEY"));
    }

    [Fact]
    public async Task AuditLogControlAppendsFirstEventWithSequenceOne()
    {
        var mapper = new InMemoryAuditLogMapper();
        var control = CreateAuditLogControl(mapper);

        var row = await control.AppendAsync(CreateRequest(AuditEventType.LOGIN_SUCCESS), CancellationToken.None);

        Assert.Equal(1, row.SequenceNo);
        Assert.Null(row.PreviousHash);
        Assert.True(CreateSigningService().Verify(row.EntryHash, row.Ed25519Signature, row.SigningKeyId));
    }

    [Fact]
    public async Task AuditLogControlLinksSecondEventToFirstHash()
    {
        var mapper = new InMemoryAuditLogMapper();
        var control = CreateAuditLogControl(mapper);

        var first = await control.AppendAsync(CreateRequest(AuditEventType.LOGIN_SUCCESS), CancellationToken.None);
        var second = await control.AppendAsync(CreateRequest(AuditEventType.SESSION_CREATED), CancellationToken.None);

        Assert.Equal(2, second.SequenceNo);
        Assert.Equal(first.EntryHash, second.PreviousHash);
    }

    [Fact]
    public async Task ConcurrentAuditAppendsProduceContiguousSequences()
    {
        var mapper = new InMemoryAuditLogMapper();
        var control = CreateAuditLogControl(mapper);

        await Task.WhenAll(Enumerable.Range(0, 25).Select(_ => control.AppendAsync(CreateRequest(AuditEventType.AUDIT_LOG_VIEWED), CancellationToken.None)));

        var rows = mapper.Rows.OrderBy(row => row.SequenceNo).ToList();
        Assert.Equal(25, rows.Count);
        Assert.Equal(Enumerable.Range(1, 25).Select(value => (long)value), rows.Select(row => row.SequenceNo));
        for (var i = 1; i < rows.Count; i++)
        {
            Assert.Equal(rows[i - 1].EntryHash, rows[i].PreviousHash);
        }
    }

    private static AuditLogControl CreateAuditLogControl(iAuditLogMapper mapper) =>
        new(mapper, new AuditHashingService(), CreateSigningService(), new AuditCanonicalizer());

    private static AuditSigningService CreateSigningService()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["AuditSigning:SigningKeyId"] = "TEST-ED25519-KEY",
            })
            .Build();
        return new AuditSigningService(configuration);
    }

    private static AuditEventRequest CreateRequest(AuditEventType eventType) =>
        new(
            eventType,
            AuditSeverity.LOW,
            "Audit unit test event.",
            new AuditActorContext(Guid.Parse("11111111-1111-1111-1111-111111111111"), "USER"),
            new AuditTargetContext(AuditTargetType.USER_ACCOUNT, Guid.Parse("11111111-1111-1111-1111-111111111111")),
            new AuditMetadataContext(null, null, DateTimeOffset.Parse("2026-07-06T00:00:00Z"), new Dictionary<string, string?> { ["safe"] = "true" }));

    private sealed class InMemoryAuditLogMapper : iAuditLogMapper
    {
        private readonly object gate = new();
        private readonly List<AuditLog> rows = [];

        public IReadOnlyList<AuditLog> Rows => rows;

        public Task<AuditLog?> GetTipAsync(CancellationToken cancellationToken)
        {
            lock (gate)
            {
                return Task.FromResult(rows.OrderByDescending(row => row.SequenceNo).FirstOrDefault());
            }
        }

        public Task<AuditLog?> GetByIdAsync(Guid auditLogId, CancellationToken cancellationToken)
        {
            lock (gate)
            {
                return Task.FromResult(rows.FirstOrDefault(row => row.AuditLogId == auditLogId));
            }
        }

        public Task<IReadOnlyList<AuditLog>> GetRangeAsync(long firstSequenceNo, long lastSequenceNo, CancellationToken cancellationToken)
        {
            lock (gate)
            {
                return Task.FromResult<IReadOnlyList<AuditLog>>(rows.Where(row => row.SequenceNo >= firstSequenceNo && row.SequenceNo <= lastSequenceNo).OrderBy(row => row.SequenceNo).ToList());
            }
        }

        public Task<PagedAuditLogResult> QueryAsync(AuditLogQuery query, CancellationToken cancellationToken)
        {
            lock (gate)
            {
                return Task.FromResult(new PagedAuditLogResult(rows, rows.Count));
            }
        }

        public Task<IReadOnlyList<AuditLog>> QueryAdminActionsAsync(Guid? targetUserId, int page, int pageSize, CancellationToken cancellationToken)
        {
            lock (gate)
            {
                return Task.FromResult<IReadOnlyList<AuditLog>>(rows.OrderByDescending(row => row.SequenceNo).ToList());
            }
        }

        public Task<AuditLog> AppendWithLockAsync(Func<AuditLog?, AuditLog> createAuditLog, CancellationToken cancellationToken)
        {
            lock (gate)
            {
                var tip = rows.OrderByDescending(row => row.SequenceNo).FirstOrDefault();
                var row = createAuditLog(tip);
                rows.Add(row);
                return Task.FromResult(row);
            }
        }

        public Task InsertAsync(AuditLog auditLog, CancellationToken cancellationToken)
        {
            lock (gate)
            {
                rows.Add(auditLog);
                return Task.CompletedTask;
            }
        }

        public Task<int> AssignAnchorAsync(long firstSequenceNo, long lastSequenceNo, Guid anchorId, CancellationToken cancellationToken)
        {
            lock (gate)
            {
                var affected = rows.Where(log => log.SequenceNo >= firstSequenceNo && log.SequenceNo <= lastSequenceNo && log.AnchorId == null).ToList();
                foreach (var log in affected) log.AnchorId = anchorId;
                return Task.FromResult(affected.Count);
            }
        }
    }
}
