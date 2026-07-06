using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Tests.Fakes;

<<<<<<< HEAD
// reads return detached clones like the real AsNoTracking mapper, so a control
// that mutates but forgets to persist gets caught
public class FakeUserAccountMapper : iUserAccountMapper
=======
// In-memory IUserAccountMapper. Reads return detached clones and only UpdateAsync writes back, mirroring the real mapper's AsNoTracking behaviour so a control that mutates but forgets to persist is caught.
public class FakeUserAccountMapper : IUserAccountMapper
>>>>>>> origin/dev
{
    private readonly Dictionary<Guid, UserAccount> _store = new();

    public void Seed(UserAccount account) => _store[account.UserId] = Clone(account);

    public Task<UserAccount?> FindByIdAsync(Guid userId)
    {
        _store.TryGetValue(userId, out var account);
        return Task.FromResult(account is null ? null : Clone(account));
    }

    public Task<UserAccount?> FindByUsernameAsync(string username)
    {
        var account = _store.Values.FirstOrDefault(a => a.Email == username);
        return Task.FromResult(account is null ? null : Clone(account));
    }

    public Task<IReadOnlyList<UserAccount>> GetAllAsync()
    {
        IReadOnlyList<UserAccount> all = _store.Values.Select(Clone).ToList();
        return Task.FromResult(all);
    }

    public Task<bool> InsertAsync(UserAccount user)
    {
        _store[user.UserId] = Clone(user);
        return Task.FromResult(true);
    }

    public Task<bool> UpdateAsync(UserAccount user)
    {
        _store[user.UserId] = Clone(user);
        return Task.FromResult(true);
    }

    public Task<bool> DeleteAsync(Guid userId) => Task.FromResult(_store.Remove(userId));

    private static UserAccount Clone(UserAccount source) => new()
    {
        UserId = source.UserId,
        Email = source.Email,
        DisplayName = source.DisplayName,
        Role = source.Role,
        AccountStatus = source.AccountStatus,
        CreatedAt = source.CreatedAt,
        UpdatedAt = source.UpdatedAt,
        LastLoginAt = source.LastLoginAt,
    };
}
