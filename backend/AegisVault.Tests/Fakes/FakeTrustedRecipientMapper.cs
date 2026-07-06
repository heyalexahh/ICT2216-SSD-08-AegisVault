using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Tests.Fakes;

// In-memory iTrustedRecipientMapper for RiskEvaluationControl's trusted-recipient rule.
public class FakeTrustedRecipientMapper : iTrustedRecipientMapper
{
    public List<TrustedRecipient> Store { get; } = new();

    public Task<bool> UserExistsAsync(Guid userId, CancellationToken cancellationToken) => Task.FromResult(true);

    public Task EnsureUserAccountAsync(Guid userId, string email, string displayName, UserRole role, CancellationToken cancellationToken) => Task.CompletedTask;

    public Task AddAsync(TrustedRecipient recipient, CancellationToken cancellationToken)
    {
        Store.Add(recipient);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<TrustedRecipient>> GetByUserIdAsync(Guid userId, bool includeRemoved, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<TrustedRecipient>>(Store
            .Where(r => r.UserId == userId && (includeRemoved || r.Status != RecipientStatus.REMOVED))
            .ToList());

    public Task<TrustedRecipient?> GetByIdAsync(Guid trustedRecipientId, CancellationToken cancellationToken)
        => Task.FromResult(Store.FirstOrDefault(r => r.TrustedRecipientId == trustedRecipientId));

    public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
