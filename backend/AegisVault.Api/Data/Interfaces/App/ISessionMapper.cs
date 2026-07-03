using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Api.Data.Interfaces.App;

public interface ISessionMapper
{
    Task<UserSession?> FindByJwtIdAsync(string jwtId);
    Task<bool> InsertAsync(UserSession session);
    Task<bool> DeleteAsync(Guid sessionId);
    Task<int> RevokeAllForUserAsync(Guid userId);
}
