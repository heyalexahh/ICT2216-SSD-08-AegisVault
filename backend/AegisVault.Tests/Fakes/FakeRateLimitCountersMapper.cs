using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Tests.Fakes;

// In-memory iRateLimitCountersMapper, just enough for AuthenticationControl's login flow.
public class FakeRateLimitCountersMapper : iRateLimitCountersMapper
{
    private readonly Dictionary<string, RateLimitCounter> _store = new();

    public Task<RateLimitCounter?> FindCountersAsync(string scopeKey, string actionType)
        => Task.FromResult(_store.GetValueOrDefault($"{scopeKey}|{actionType}"));

    public Task InsertOrUpdateAsync(RateLimitCounter counters)
    {
        _store[$"{counters.ScopeKey}|{counters.ActionType}"] = counters;
        return Task.CompletedTask;
    }

    public Task ResetCounterAsync(Guid rateLimitCounterId)
    {
        var counter = _store.Values.FirstOrDefault(item => item.RateLimitCounterId == rateLimitCounterId);
        if (counter is not null) counter.AttemptCount = 0;
        return Task.CompletedTask;
    }

    // same as the real SQL upsert: bump the count (or restart if the window lapsed) and return it
    public Task<int> IncrementAndGetAsync(string scopeKey, ScopeType scopeType, ActionType actionType, int windowMinutes)
    {
        var key = $"{scopeKey}|{actionType}";
        var now = DateTimeOffset.UtcNow;
        if (!_store.TryGetValue(key, out var counter))
        {
            counter = new RateLimitCounter
            {
                RateLimitCounterId = Guid.NewGuid(),
                ScopeKey = scopeKey,
                ScopeType = scopeType,
                ActionType = actionType,
                AttemptCount = 0,
                WindowStartAt = now,
                ExpiresAt = now.AddMinutes(windowMinutes),
            };
            _store[key] = counter;
        }
        if (now > counter.ExpiresAt)
        {
            counter.AttemptCount = 1;
            counter.WindowStartAt = now;
            counter.ExpiresAt = now.AddMinutes(windowMinutes);
        }
        else
        {
            counter.AttemptCount += 1;
        }
        return Task.FromResult(counter.AttemptCount);
    }

    public Task ResetCounterByScopeAsync(string scopeKey, ActionType actionType)
    {
        if (_store.TryGetValue($"{scopeKey}|{actionType}", out var counter)) counter.AttemptCount = 0;
        return Task.CompletedTask;
    }
}
