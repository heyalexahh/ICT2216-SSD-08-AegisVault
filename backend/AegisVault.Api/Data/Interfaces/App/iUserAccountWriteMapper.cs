using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Api.Data.Interfaces.App;

public interface iUserAccountWriteMapper
{
    Task<bool> InsertAsync(UserAccount user);
    Task<bool> UpdateAsync(UserAccount user);
    Task<bool> DeleteAsync(Guid userId);
}