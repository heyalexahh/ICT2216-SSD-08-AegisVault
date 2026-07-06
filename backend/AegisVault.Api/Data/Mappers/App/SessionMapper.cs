using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Data.UnitOfWork;
using AegisVault.Api.Domain.Entities.App;
using Microsoft.EntityFrameworkCore;

namespace AegisVault.Api.Data.Mappers.App;

public class SessionMapper : iSessionMapper
{
    private readonly AppDbContext _context;

    public SessionMapper(AppDbContext context)
    {
        _context = context;
    }

    public async Task<UserSession?> FindByJwtIdAsync(string jwtId)
    {
        return await _context.UserSessions
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.JwtId == jwtId);
    }

    public async Task<bool> InsertAsync(UserSession session)
    {
        await _context.UserSessions.AddAsync(session);
        return await _context.SaveChangesAsync() > 0;
    }

    public async Task<bool> DeleteAsync(Guid sessionId)
    {
        var session = await _context.UserSessions.FindAsync(sessionId);
        if (session == null) return false;

        session.RevokedAt = DateTimeOffset.UtcNow;

        _context.UserSessions.Update(session);
        return await _context.SaveChangesAsync() > 0;
    }

<<<<<<< HEAD
    // soft-revoke all of a user's sessions, used on password reset (SFR-1.12) and admin disable (FR-6.2)
=======
    // Soft-revokes every un-revoked session for the given user. Used on password reset
    // (SFR-1.12) and on administrator account disable (FR-6.2). Returns the number of rows updated.
>>>>>>> origin/dev
    public async Task<int> RevokeAllForUserAsync(Guid userId)
    {
        return await _context.UserSessions
            .Where(s => s.UserId == userId && s.RevokedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(s => s.RevokedAt, (DateTimeOffset?)DateTimeOffset.UtcNow));
    }
<<<<<<< HEAD

    public async Task TouchAsync(string jwtId, DateTimeOffset newIdleDeadline)
    {
        await _context.UserSessions
            .Where(s => s.JwtId == jwtId && s.RevokedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(s => s.ExpiresAt, newIdleDeadline));
    }

    // hard-delete rows past their idle deadline or already revoked
    public async Task<int> DeleteExpiredAsync(DateTimeOffset cutoffUtc)
    {
        return await _context.UserSessions
            .Where(s => s.ExpiresAt < cutoffUtc || s.RevokedAt != null)
            .ExecuteDeleteAsync();
    }
=======
>>>>>>> origin/dev
}