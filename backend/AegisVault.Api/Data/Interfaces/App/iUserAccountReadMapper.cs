using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Api.Data.Interfaces.App;

public interface iUserAccountReadMapper
{
    Task<UserAccount?> FindByUsernameAsync(string username);
    Task<UserAccount?> FindByIdAsync(Guid userId);
    Task<IReadOnlyList<UserAccount>> GetAllAsync();
}