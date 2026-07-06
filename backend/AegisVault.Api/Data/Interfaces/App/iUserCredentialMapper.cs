using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Api.Data.Interfaces.App;

public interface iUserCredentialMapper
{
    Task<UserCredentials?> FindCredentialByUserIdAsync(Guid userId);
    Task UpdatePasswordHashAsync(Guid userId, string passwordHash);
    Task UpdateTotpSecretAsync(Guid userId, string totpSecretEncrypted);
    Task SetTotpEnabledAsync(Guid userId, bool enabled);
    Task UpdateFailedLoginCountAsync(Guid userId, int count);
    Task UpdateLockedUntilAsync(Guid userId, DateTimeOffset? lockedUntil);
    Task UpdateTotpLastStepAsync(Guid userId, long step);
}