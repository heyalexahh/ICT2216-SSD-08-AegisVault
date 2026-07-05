using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Api.Data.Interfaces.App;

public interface IRateLimitCountersMapper
{
    Task<RateLimitCounter?> FindCountersAsync(string scopeKey, string actionType);
    Task InsertOrUpdateAsync(RateLimitCounter counters);
    Task ResetCounterAsync(Guid rateLimitCounterId);
}
