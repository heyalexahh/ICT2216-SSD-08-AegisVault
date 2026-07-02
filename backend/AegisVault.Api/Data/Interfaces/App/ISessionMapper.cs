using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Api.Data.Interfaces.App;

public interface ISessionMapper
{
    Task<UserSession?> FindByTokenAsync(string token);
    Task<bool> InsertAsync(UserSession session);
    Task<bool> DeleteAsync(Guid sessionId);
}
