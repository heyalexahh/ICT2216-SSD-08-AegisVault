using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Data.UnitOfWork;
using AegisVault.Api.Domain.Entities.App;
using Microsoft.EntityFrameworkCore;

namespace AegisVault.Api.Data.Mappers.App;
public class RateLimitCountersMapper : IRateLimitCountersMapper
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
            // existing is already tracked; copy the incoming values onto it rather than
            // attaching a second instance with the same PK (which throws).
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
}