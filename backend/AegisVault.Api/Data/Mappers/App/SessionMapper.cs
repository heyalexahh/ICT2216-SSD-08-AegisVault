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

    // soft-revoke all of a user's sessions, used on password reset (SFR-1.12) and admin disable (FR-6.2)
    public async Task<int> RevokeAllForUserAsync(Guid userId)
    {
        return await _context.UserSessions
            .Where(s => s.UserId == userId && s.RevokedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(s => s.RevokedAt, (DateTimeOffset?)DateTimeOffset.UtcNow));
    }

    // everything that's still live (not revoked, not past its idle deadline), newest first
    public async Task<IReadOnlyList<UserSession>> GetActiveByUserIdAsync(Guid userId)
    {
        var now = DateTimeOffset.UtcNow;
        return await _context.UserSessions
            .AsNoTracking()
            .Where(s => s.UserId == userId && s.RevokedAt == null && s.ExpiresAt > now)
            .OrderByDescending(s => s.IssuedAt)
            .ToListAsync();
    }

    // the userId in the where clause is what stops one user revoking another's session
    public async Task<bool> RevokeByIdForUserAsync(Guid sessionId, Guid userId)
    {
        var affected = await _context.UserSessions
            .Where(s => s.SessionId == sessionId && s.UserId == userId && s.RevokedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(s => s.RevokedAt, (DateTimeOffset?)DateTimeOffset.UtcNow));
        return affected > 0;
    }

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
}