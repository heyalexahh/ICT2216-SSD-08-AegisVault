using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Api.Data.Interfaces.App;

public interface iUserRiskThresholdReadMapper
{
    Task<bool> UserExistsAsync(Guid userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<UserRiskThreshold>> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken);
}
