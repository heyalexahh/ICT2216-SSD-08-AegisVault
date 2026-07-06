using AegisVault.Api.Domain.Controls;
using AegisVault.Tests.Fakes;
using Xunit;

namespace AegisVault.Tests.Domain.Controls;

// FR-6.3: administrators configure system-wide risk parameters.
// SFR-6.3: an administrator cannot set bounds outside the platform-enforced limits (which would
// disable risk evaluation or let users bypass high-risk re-authentication).
public class SystemRiskParametersControlTests
{
    // The control treats this well-known id as the bootstrap admin, bypassing the user-exists lookup.
    private static readonly Guid AdminId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private readonly FakeSystemRiskParametersStore _store = new();

    private SystemRiskParametersControl CreateControl() => new(_store, _store, _store, _store);

    [Fact]
    public async Task GetSystemParametersAsync_SeedsAndReturnsDefaults()
    {
        var parameters = await CreateControl().GetSystemParametersAsync(CancellationToken.None);

        Assert.Contains(parameters, p => p.ParameterCode == "HIGH_VALUE_TRANSACTION_THRESHOLD" && p.DefaultValue == "10000");
        Assert.NotEmpty(parameters);
    }

    [Fact]
    public async Task UpdateSystemParametersAsync_WithinPlatformBounds_UpdatesValue()
    {
        var control = CreateControl();

        var result = await control.UpdateSystemParametersAsync(
            AdminId,
            new[] { new UpdateSystemRiskParameterRequest("HIGH_VALUE_TRANSACTION_THRESHOLD", "20000", "1000", "50000") },
            CancellationToken.None);

        Assert.Equal("20000", result.Single(p => p.ParameterCode == "HIGH_VALUE_TRANSACTION_THRESHOLD").DefaultValue);
    }

    [Fact]
    public async Task UpdateSystemParametersAsync_MaxAbovePlatformCeiling_Throws()
    {
        var control = CreateControl();

        // Platform ceiling for HIGH_VALUE_TRANSACTION_THRESHOLD is 100000; 200000 must be rejected (SFR-6.3).
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => control.UpdateSystemParametersAsync(
                AdminId,
                new[] { new UpdateSystemRiskParameterRequest("HIGH_VALUE_TRANSACTION_THRESHOLD", "20000", "1000", "200000") },
                CancellationToken.None));
    }

    [Fact]
    public async Task UpdateSystemParametersAsync_DefaultBelowPlatformFloor_Throws()
    {
        var control = CreateControl();

        // Platform floor is 100; a default of 10 must be rejected.
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => control.UpdateSystemParametersAsync(
                AdminId,
                new[] { new UpdateSystemRiskParameterRequest("HIGH_VALUE_TRANSACTION_THRESHOLD", "10", "1", "50000") },
                CancellationToken.None));
    }

    [Fact]
    public async Task UpdateSystemParametersAsync_UnknownParameter_Throws()
    {
        var control = CreateControl();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => control.UpdateSystemParametersAsync(
                AdminId,
                new[] { new UpdateSystemRiskParameterRequest("NOT_A_REAL_PARAMETER", "5", null, null) },
                CancellationToken.None));
    }

    [Fact]
    public async Task UpdateSystemParametersAsync_MinExceedsMax_Throws()
    {
        var control = CreateControl();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => control.UpdateSystemParametersAsync(
                AdminId,
                new[] { new UpdateSystemRiskParameterRequest("HIGH_VALUE_TRANSACTION_THRESHOLD", "20000", "40000", "30000") },
                CancellationToken.None));
    }

    [Fact]
    public async Task UpdateSystemParametersAsync_UnknownAdmin_ThrowsNotFound()
    {
        _store.UserExists = false;

        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => CreateControl().UpdateSystemParametersAsync(
                Guid.NewGuid(),
                new[] { new UpdateSystemRiskParameterRequest("HIGH_VALUE_TRANSACTION_THRESHOLD", "20000", null, null) },
                CancellationToken.None));
    }
}
