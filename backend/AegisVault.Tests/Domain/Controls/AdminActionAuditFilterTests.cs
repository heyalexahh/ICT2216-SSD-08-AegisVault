using AegisVault.Api.Controllers;
using AegisVault.Api.Data.Mappers.Audit;
using AegisVault.Api.Domain.Entities.Audit;
using AegisVault.Api.Middleware;
using Xunit;

namespace AegisVault.Tests.Domain.Controls;

// Function 7 (audit) hook over Function 6 (admin) mutations: verifies the pure decisions the
// filter makes — which event type an action maps to, how the admin's reason is captured into
// the immutable summary, and that the reader's allowlist can't drift from the filter.
public class AdminActionAuditFilterTests
{
    [Theory]
    [InlineData("Disable", AuditEventType.ADMIN_ACCOUNT_DISABLED)]
    [InlineData("Enable", AuditEventType.ADMIN_ACCOUNT_ENABLED)]
    [InlineData("Unlock", AuditEventType.ADMIN_ACCOUNT_UNLOCKED)]
    [InlineData("ForcePasswordReset", AuditEventType.ADMIN_PASSWORD_RESET_FORCED)]
    public void ResolveEventMapsKnownActionsToSpecificEventTypes(string actionName, AuditEventType expected)
    {
        var (type, summary) = AdminActionAuditFilter.ResolveEvent(actionName);

        Assert.Equal(expected, type);
        Assert.False(string.IsNullOrWhiteSpace(summary));
    }

    [Fact]
    public void ResolveEventFallsBackToAdminActionForUnknownAction()
    {
        var (type, summary) = AdminActionAuditFilter.ResolveEvent("SomeNewAction");

        Assert.Equal(AuditEventType.ADMIN_ACTION, type);
        Assert.Contains("SomeNewAction", summary);
    }

    [Fact]
    public void ResolveEventIsCaseInsensitive()
    {
        var (type, _) = AdminActionAuditFilter.ResolveEvent("disable");

        Assert.Equal(AuditEventType.ADMIN_ACCOUNT_DISABLED, type);
    }

    [Fact]
    public void ExtractReasonReadsReasonFromRequestDto()
    {
        var arguments = new object?[] { Guid.NewGuid(), new AdminActionReasonRequest("Compromised login report") };

        var reason = AdminActionAuditFilter.ExtractReason(arguments);

        Assert.Equal("Compromised login report", reason);
    }

    [Fact]
    public void ExtractReasonIgnoresArgumentsWithoutAReasonProperty()
    {
        var arguments = new object?[] { Guid.NewGuid(), 42, "not a dto" };

        Assert.Null(AdminActionAuditFilter.ExtractReason(arguments));
    }

    [Fact]
    public void ExtractReasonTreatsWhitespaceAndNullAsAbsent()
    {
        var whitespace = new object?[] { new AdminActionReasonRequest("   ") };
        var missing = new object?[] { new AdminActionReasonRequest(null), null };

        Assert.Null(AdminActionAuditFilter.ExtractReason(whitespace));
        Assert.Null(AdminActionAuditFilter.ExtractReason(missing));
    }

    [Fact]
    public void ComposeSummaryLeavesBaseUnchangedWhenNoReason()
    {
        const string baseSummary = "Administrator unlocked a user account.";

        Assert.Equal(baseSummary, AdminActionAuditFilter.ComposeSummary(baseSummary, null));
        Assert.Equal(baseSummary, AdminActionAuditFilter.ComposeSummary(baseSummary, "   "));
    }

    [Fact]
    public void ComposeSummaryAppendsTrimmedReason()
    {
        var summary = AdminActionAuditFilter.ComposeSummary("Administrator disabled a user account.", "  fraud report  ");

        Assert.Equal("Administrator disabled a user account. Reason: fraud report", summary);
    }

    [Fact]
    public void ComposeSummaryCapsReasonLengthBeforeItEntersTheChain()
    {
        var longReason = new string('x', AdminActionAuditFilter.MaxReasonLength + 250);

        var summary = AdminActionAuditFilter.ComposeSummary("Base.", longReason);

        var appended = summary["Base. Reason: ".Length..];
        Assert.Equal(AdminActionAuditFilter.MaxReasonLength, appended.Length);
    }

    // guard against drift: everything the filter can write must be readable by the admin history
    // path, otherwise a real admin action would silently vanish from the view.
    [Fact]
    public void ReaderAllowlistCoversEveryEventTypeTheFilterCanEmit()
    {
        foreach (var (type, _) in AdminActionAuditFilter.Mapped.Values)
        {
            Assert.Contains(type, AuditLogMapper.AdminEventTypes);
        }

        Assert.Contains(AuditEventType.ADMIN_ACTION, AuditLogMapper.AdminEventTypes);
    }
}
