using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Data.UnitOfWork;
using AegisVault.Api.Domain.Entities.App;
using Microsoft.EntityFrameworkCore;

namespace AegisVault.Api.Data.Mappers.App;
public class RateLimitCountersMapper : iRateLimitCountersMapper
{
    private readonly AppDbContext _context;

    public RateLimitCountersMapper(AppDbContext context)
    {
        _context = context;
    }

    public async Task<RateLimitCounter?> FindCountersAsync(string scopeKey, string actionType)
    {
        return await _context.RateLimitCounters
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.ScopeKey == scopeKey && r.ActionType.ToString() == actionType);
    }

    public async Task InsertOrUpdateAsync(RateLimitCounter counters)
    {
        var existing = await _context.RateLimitCounters
            .FirstOrDefaultAsync(r => r.RateLimitCounterId == counters.RateLimitCounterId);

        if (existing == null)
        {
            await _context.RateLimitCounters.AddAsync(counters);
        }
        else
        {
            // existing is already tracked, attaching a second instance with the same PK throws
            _context.Entry(existing).CurrentValues.SetValues(counters);
        }
        await _context.SaveChangesAsync();
    }

    public async Task ResetCounterAsync(Guid rateLimitCounterId)
    {
        var counter = await _context.RateLimitCounters.FindAsync(rateLimitCounterId);
        if (counter != null)
        {
            counter.AttemptCount = 0;
            counter.WindowStartAt = DateTime.UtcNow;
            _context.RateLimitCounters.Update(counter);
            await _context.SaveChangesAsync();
        }
    }

    // one INSERT..ON CONFLICT that bumps the count (or restarts an expired window) and returns the
    // new value. needs the ux_rate_limit_scope_action unique index from migration V2 for ON CONFLICT.
    public async Task<int> IncrementAndGetAsync(string scopeKey, ScopeType scopeType, ActionType actionType, int windowMinutes)
    {
        const string sql = @"
INSERT INTO users.rate_limit_counters
    (rate_limit_counter_id, scope_type, scope_key, action_type, attempt_count, window_start_at, expires_at, last_attempt_at)
VALUES (gen_random_uuid(), {0}::users.scope_type, {1}, {2}::users.action_type, 1, now(), now() + make_interval(mins => {3}), now())
ON CONFLICT (scope_key, action_type) DO UPDATE SET
    attempt_count   = CASE WHEN users.rate_limit_counters.expires_at < now() THEN 1 ELSE users.rate_limit_counters.attempt_count + 1 END,
    window_start_at = CASE WHEN users.rate_limit_counters.expires_at < now() THEN now() ELSE users.rate_limit_counters.window_start_at END,
    expires_at      = CASE WHEN users.rate_limit_counters.expires_at < now() THEN now() + make_interval(mins => {3}) ELSE users.rate_limit_counters.expires_at END,
    last_attempt_at = now()
RETURNING attempt_count AS ""Value""";

        var result = await _context.Database
            .SqlQueryRaw<int>(sql, scopeType.ToString(), scopeKey, actionType.ToString(), windowMinutes)
            .ToListAsync();
        return result.Single();
    }

    public async Task ResetCounterByScopeAsync(string scopeKey, ActionType actionType)
    {
        await _context.Database.ExecuteSqlInterpolatedAsync(
            $@"UPDATE users.rate_limit_counters SET attempt_count = 0, window_start_at = now()
               WHERE scope_key = {scopeKey} AND action_type = {actionType.ToString()}::users.action_type");
    }
}