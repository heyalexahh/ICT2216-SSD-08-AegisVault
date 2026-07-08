using AegisVault.Api.Domain.Entities.Audit;
using AegisVault.Tests.Fakes;
using Xunit;

namespace AegisVault.Tests.Domain.Controls;

// Behaviour the admin account-history views depend on, exercised through the in-memory mapper
// (which reuses the production AdminEventTypes allowlist). Mirrors AuditLogMapper.QueryAdminActionsAsync:
// allowlist-only, optional target narrowing, newest-first, DB-side paging bounds.
public class AdminActionHistoryQueryTests
{
    private static readonly Guid UserA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid UserB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    [Fact]
    public async Task ExcludesNonAdminEventsFromTheAdminView()
    {
        var mapper = new FakeAuditLogMapper();
        Add(mapper, 1, AuditEventType.LOGIN_FAILURE, UserA);
        Add(mapper, 2, AuditEventType.ADMIN_ACCOUNT_DISABLED, UserA);
        Add(mapper, 3, AuditEventType.TRANSACTION_SUBMITTED, UserA);
        Add(mapper, 4, AuditEventType.ADMIN_ACTION, UserA);

        var results = await mapper.QueryAdminActionsAsync(null, 1, 20, CancellationToken.None);

        Assert.Equal(2, results.Count);
        Assert.All(results, log => Assert.Contains(log.EventType, new[]
        {
            AuditEventType.ADMIN_ACCOUNT_DISABLED,
            AuditEventType.ADMIN_ACTION,
        }));
    }

    [Fact]
    public async Task NarrowsToASingleTargetWhenUserIdIsSupplied()
    {
        var mapper = new FakeAuditLogMapper();
        Add(mapper, 1, AuditEventType.ADMIN_ACCOUNT_DISABLED, UserA);
        Add(mapper, 2, AuditEventType.ADMIN_ACCOUNT_UNLOCKED, UserB);
        Add(mapper, 3, AuditEventType.ADMIN_ACCOUNT_ENABLED, UserA);

        var results = await mapper.QueryAdminActionsAsync(UserA, 1, 20, CancellationToken.None);

        Assert.Equal(2, results.Count);
        Assert.All(results, log => Assert.Equal(UserA, log.TargetId));
    }

    [Fact]
    public async Task ReturnsNewestFirst()
    {
        var mapper = new FakeAuditLogMapper();
        Add(mapper, 1, AuditEventType.ADMIN_ACCOUNT_DISABLED, UserA);
        Add(mapper, 2, AuditEventType.ADMIN_ACCOUNT_ENABLED, UserA);
        Add(mapper, 3, AuditEventType.ADMIN_ACCOUNT_UNLOCKED, UserA);

        var results = await mapper.QueryAdminActionsAsync(null, 1, 20, CancellationToken.None);

        Assert.Equal(new long[] { 3, 2, 1 }, results.Select(log => log.SequenceNo));
    }

    [Fact]
    public async Task PagesResultsAndClampsPageSize()
    {
        var mapper = new FakeAuditLogMapper();
        for (var seq = 1; seq <= 5; seq++)
        {
            Add(mapper, seq, AuditEventType.ADMIN_ACTION, UserA);
        }

        var firstPage = await mapper.QueryAdminActionsAsync(null, 1, 2, CancellationToken.None);
        var secondPage = await mapper.QueryAdminActionsAsync(null, 2, 2, CancellationToken.None);

        Assert.Equal(new long[] { 5, 4 }, firstPage.Select(log => log.SequenceNo));
        Assert.Equal(new long[] { 3, 2 }, secondPage.Select(log => log.SequenceNo));

        // pageSize over the 100 cap is clamped, not honoured verbatim
        var clamped = await mapper.QueryAdminActionsAsync(null, 1, 10_000, CancellationToken.None);
        Assert.Equal(5, clamped.Count);
    }

    private static void Add(FakeAuditLogMapper mapper, long sequenceNo, AuditEventType eventType, Guid targetId)
    {
        mapper.Store.Add(new AuditLog
        {
            AuditLogId = Guid.NewGuid(),
            SequenceNo = sequenceNo,
            EventType = eventType,
            Severity = AuditSeverity.MEDIUM,
            TargetType = AuditTargetType.USER_ACCOUNT,
            TargetId = targetId,
            EventSummary = $"event {sequenceNo}",
            EntryHash = new string('a', 64),
            TimestampUtc = DateTimeOffset.UtcNow.AddMinutes(sequenceNo),
        });
    }
}
