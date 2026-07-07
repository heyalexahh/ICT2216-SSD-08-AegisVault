using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Api.Data.Interfaces.App;

public interface iSessionMapper
{
    Task<UserSession?> FindByJwtIdAsync(string jwtId);
    Task<bool> InsertAsync(UserSession session);
    Task<bool> DeleteAsync(Guid sessionId);
    Task<int> RevokeAllForUserAsync(Guid userId);
    // the still-live sessions on an account, so the owner can see where they're signed in (FR-1.4)
    Task<IReadOnlyList<UserSession>> GetActiveByUserIdAsync(Guid userId);
    // sign out a single session, but only if it's the caller's own (can't touch someone else's)
    Task<bool> RevokeByIdForUserAsync(Guid sessionId, Guid userId);
    // slide the idle deadline forward on activity (NFSR-3.1)
    Task TouchAsync(string jwtId, DateTimeOffset newIdleDeadline);
    // scheduled cleanup of expired/revoked rows (FSR-4.2)
    Task<int> DeleteExpiredAsync(DateTimeOffset cutoffUtc);
}