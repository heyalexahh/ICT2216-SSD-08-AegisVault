using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Api.Data.Interfaces.App;

public interface IUserRiskThresholdMapper
{
    Task<bool> UserExistsAsync(Guid userId, CancellationToken cancellationToken);
    Task EnsureUserAccountAsync(Guid userId, string email, string displayName, UserRole role, CancellationToken cancellationToken);
    Task<IReadOnlyList<UserRiskThreshold>> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken);
    Task UpsertAsync(Guid userId, Guid parameterId, string thresholdValue, DateTimeOffset updatedAt, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
