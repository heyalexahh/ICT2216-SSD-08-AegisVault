using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Data.UnitOfWork;
using AegisVault.Api.Domain.Entities.App;
using Microsoft.EntityFrameworkCore;

namespace AegisVault.Api.Data.Mappers.App;

public class SessionMapper : ISessionMapper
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

    // Soft-revokes every un-revoked session for the given user. Used on password reset
    // (SFR-1.12) and on administrator account disable (FR-6.2). Returns the number of rows updated.
    public async Task<int> RevokeAllForUserAsync(Guid userId)
    {
        return await _context.UserSessions
            .Where(s => s.UserId == userId && s.RevokedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(s => s.RevokedAt, (DateTimeOffset?)DateTimeOffset.UtcNow));
    }
}