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

    public async Task<UserSession?> FindByTokenAsync(string token)
    {
        return await _context.UserSessions
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.TokenHash == token);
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
}