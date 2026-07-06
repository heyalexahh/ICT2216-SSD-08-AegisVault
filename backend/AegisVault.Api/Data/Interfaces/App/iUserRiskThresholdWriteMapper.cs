namespace AegisVault.Api.Data.Interfaces.App;

<<<<<<<< HEAD:backend/AegisVault.Api/Data/Interfaces/App/iUserRiskThresholdWriteMapper.cs
public interface iUserRiskThresholdWriteMapper
{
    Task EnsureUserAccountAsync(Guid userId, string email, string displayName, UserRole role, CancellationToken cancellationToken);
    Task UpsertAsync(Guid userId, Guid parameterId, string thresholdValue, DateTimeOffset updatedAt, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
========
public interface IUserRiskThresholdMapper : iUserRiskThresholdReadMapper, iUserRiskThresholdWriteMapper
{
>>>>>>>> origin/dev:backend/AegisVault.Api/Data/Interfaces/App/IUserRiskThresholdMapper.cs
}
