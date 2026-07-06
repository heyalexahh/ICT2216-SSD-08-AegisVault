using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Tests.Fakes;

<<<<<<< HEAD
// In-memory iUserCredentialMapper. Tests seed a credential row then assert on LockedUntil / FailedLoginCount after unlock.
public class FakeUserCredentialMapper : iUserCredentialMapper
=======
// In-memory IUserCredentialMapper. Tests seed a credential row then assert on LockedUntil / FailedLoginCount after unlock.
public class FakeUserCredentialMapper : IUserCredentialMapper
>>>>>>> origin/dev
{
    private readonly Dictionary<Guid, UserCredentials> _store = new();

    public void Seed(UserCredentials credentials) => _store[credentials.UserId] = credentials;

    public UserCredentials? Get(Guid userId) => _store.GetValueOrDefault(userId);

    public Task<UserCredentials?> FindCredentialByUserIdAsync(Guid userId)
        => Task.FromResult(_store.GetValueOrDefault(userId));

    public Task UpdateLockedUntilAsync(Guid userId, DateTimeOffset? lockedUntil)
    {
        if (_store.TryGetValue(userId, out var c)) c.LockedUntil = lockedUntil;
        return Task.CompletedTask;
    }

    public Task UpdateFailedLoginCountAsync(Guid userId, int count)
    {
        if (_store.TryGetValue(userId, out var c)) c.FailedLoginCount = count;
        return Task.CompletedTask;
    }

    public Task UpdatePasswordHashAsync(Guid userId, string passwordHash)
    {
        if (_store.TryGetValue(userId, out var c)) c.PasswordHash = passwordHash;
        return Task.CompletedTask;
    }

    public Task UpdateTotpSecretAsync(Guid userId, string totpSecretEncrypted)
    {
        if (_store.TryGetValue(userId, out var c)) c.TotpSecretEncrypted = totpSecretEncrypted;
        return Task.CompletedTask;
    }

    public Task SetTotpEnabledAsync(Guid userId, bool enabled)
    {
        if (_store.TryGetValue(userId, out var c)) c.TotpEnabled = enabled;
        return Task.CompletedTask;
    }
}
