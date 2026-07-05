using AegisVault.Api.Domain.Controls;
using AegisVault.Tests.Fakes;
using Xunit;

namespace AegisVault.Tests.Domain.Controls;

// SFR-6.3 — an admin must not be able to widen risk-parameter bounds past the platform limits, which would disable risk evaluation or let transactions bypass mandatory high-risk re-authentication.
public class UserRiskThresholdsControlSfr63Tests
{
    private static readonly Guid AdminId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private UserRiskThresholdsControl CreateControl()
        => new(new FakeSystemRiskParametersMapper(), new FakeUserRiskThresholdMapper());

    private Task UpdateOne(string code, string defaultValue, string? min, string? max)
        => CreateControl().UpdateSystemParametersAsync(
            AdminId,
            new[] { new UpdateSystemRiskParameterRequest(code, defaultValue, min, max) },
            CancellationToken.None);

    [Fact]
    public async Task UpdateSystemParametersAsync_CriticalRiskThreshold_RejectsMaxAboveCeiling()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => UpdateOne("CRITICAL_RISK_THRESHOLD", "10000", "1000", "5000000"));
    }

    [Fact]
    public async Task UpdateSystemParametersAsync_CriticalRiskThreshold_RejectsMinBelowCeiling()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => UpdateOne("CRITICAL_RISK_THRESHOLD", "10000", "0", "50000"));
    }

    [Fact]
    public async Task UpdateSystemParametersAsync_HighRiskThreshold_RejectsMaxAboveCeiling()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => UpdateOne("HIGH_RISK_THRESHOLD", "7500", "100", "2000000"));
    }

    [Fact]
    public async Task UpdateSystemParametersAsync_WithinPlatformCeilings_Succeeds()
    {
        var control = CreateControl();

        var updates = new[]
        {
            new UpdateSystemRiskParameterRequest("HIGH_VALUE_TRANSACTION_THRESHOLD", "10000", "1000", "50000"),
            new UpdateSystemRiskParameterRequest("MEDIUM_RISK_THRESHOLD", "2500", "100", "1000000"),
            new UpdateSystemRiskParameterRequest("HIGH_RISK_THRESHOLD", "7500", "100", "1000000"),
            new UpdateSystemRiskParameterRequest("CRITICAL_RISK_THRESHOLD", "10000", "1000", "50000"),
            new UpdateSystemRiskParameterRequest("REPEATED_TRANSACTION_COUNT", "3", "1", "20"),
            new UpdateSystemRiskParameterRequest("REPEATED_ACTIVITY_WINDOW_HOURS", "24", "1", "720"),
        };

        var result = await control.UpdateSystemParametersAsync(AdminId, updates, CancellationToken.None);

        Assert.Equal(6, result.Count);
    }
}
