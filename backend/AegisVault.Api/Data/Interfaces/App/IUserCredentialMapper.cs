using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Api.Data.Interfaces.App;

public interface IUserCredentialMapper
{
    Task InsertUserCredentialAsync(UserCredentials credential);
    Task<UserCredentials?> FindCredentialByUserIdAsync(Guid userId);
    Task UpdatePasswordHashAsync(Guid userId, string passwordHash);
    Task UpdateTotpSecretAsync(Guid userId, string totpSecretEncrypted);
    Task UpdateFailedLoginCountAsync(Guid userId, int count);
    Task UpdateLockedUntilAsync(Guid userId, DateTimeOffset? lockedUntil);
}