using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Tests.Fakes;

<<<<<<< HEAD
// In-memory iSessionMapper. Tests seed sessions then assert RevokeAllForUserAsync soft-revoked them (RevokedAt set, not removed).
public class FakeSessionMapper : iSessionMapper
=======
// In-memory ISessionMapper. Tests seed sessions then assert RevokeAllForUserAsync soft-revoked them (RevokedAt set, not removed).
public class FakeSessionMapper : ISessionMapper
>>>>>>> origin/dev
{
    private readonly List<UserSession> _sessions = new();

    public void Seed(UserSession session) => _sessions.Add(session);

    public IReadOnlyList<UserSession> SessionsFor(Guid userId) => _sessions.Where(s => s.UserId == userId).ToList();

    public Task<UserSession?> FindByJwtIdAsync(string jwtId)
        => Task.FromResult(_sessions.FirstOrDefault(s => s.JwtId == jwtId));

    public Task<bool> InsertAsync(UserSession session)
    {
        _sessions.Add(session);
        return Task.FromResult(true);
    }

    public Task<bool> DeleteAsync(Guid sessionId)
    {
        var session = _sessions.FirstOrDefault(s => s.SessionId == sessionId);
        if (session is null) return Task.FromResult(false);
        session.RevokedAt = DateTimeOffset.UtcNow;
        return Task.FromResult(true);
    }

    public Task<int> RevokeAllForUserAsync(Guid userId)
    {
        var active = _sessions.Where(s => s.UserId == userId && s.RevokedAt == null).ToList();
        var now = DateTimeOffset.UtcNow;
        foreach (var session in active) session.RevokedAt = now;
        return Task.FromResult(active.Count);
    }
<<<<<<< HEAD

    public Task TouchAsync(string jwtId, DateTimeOffset newIdleDeadline)
    {
        var session = _sessions.FirstOrDefault(s => s.JwtId == jwtId && s.RevokedAt == null);
        if (session is not null) session.ExpiresAt = newIdleDeadline;
        return Task.CompletedTask;
    }

    public Task<int> DeleteExpiredAsync(DateTimeOffset cutoffUtc)
    {
        var removed = _sessions.RemoveAll(s => s.ExpiresAt < cutoffUtc || s.RevokedAt != null);
        return Task.FromResult(removed);
    }
=======
>>>>>>> origin/dev
}
