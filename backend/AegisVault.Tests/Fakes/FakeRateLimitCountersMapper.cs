using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Tests.Fakes;

<<<<<<< HEAD
// In-memory iRateLimitCountersMapper, just enough for AuthenticationControl's login flow.
public class FakeRateLimitCountersMapper : iRateLimitCountersMapper
=======
// In-memory IRateLimitCountersMapper, just enough for AuthenticationControl's login flow.
public class FakeRateLimitCountersMapper : IRateLimitCountersMapper
>>>>>>> origin/dev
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
}
