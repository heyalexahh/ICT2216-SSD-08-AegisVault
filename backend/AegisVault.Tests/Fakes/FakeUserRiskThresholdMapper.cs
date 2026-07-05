using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Tests.Fakes;

// Minimal in-memory IUserRiskThresholdMapper. The SFR-6.3 tests drive system-parameter updates as the dev admin, so only EnsureUserAccountAsync needs to do anything meaningful.
public class FakeUserRiskThresholdMapper : IUserRiskThresholdMapper
{
    public Task<bool> UserExistsAsync(Guid userId, CancellationToken cancellationToken) => Task.FromResult(true);

    public Task EnsureUserAccountAsync(Guid userId, string email, string displayName, UserRole role, CancellationToken cancellationToken) => Task.CompletedTask;

    public Task<IReadOnlyList<UserRiskThreshold>> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<UserRiskThreshold>>(new List<UserRiskThreshold>());

    public Task UpsertAsync(Guid userId, Guid parameterId, string thresholdValue, DateTimeOffset updatedAt, CancellationToken cancellationToken) => Task.CompletedTask;

    public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
