using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Api.Data.Interfaces.App;

public interface iRateLimitCountersMapper
{
    Task<RateLimitCounter?> FindCountersAsync(string scopeKey, string actionType);
    Task InsertOrUpdateAsync(RateLimitCounter counters);
    Task ResetCounterAsync(Guid rateLimitCounterId);

    // bump the counter for (scopeKey, actionType) and hand back the new value in one statement, so
    // two racing requests can't both read the old count and slip past the limit
    Task<int> IncrementAndGetAsync(string scopeKey, ScopeType scopeType, ActionType actionType, int windowMinutes);
    Task ResetCounterByScopeAsync(string scopeKey, ActionType actionType);
}
