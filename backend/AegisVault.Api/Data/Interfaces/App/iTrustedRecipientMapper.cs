using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Api.Data.Interfaces.App;

public interface iTrustedRecipientMapper
{
    Task<bool> UserExistsAsync(Guid userId, CancellationToken cancellationToken);
    Task EnsureUserAccountAsync(Guid userId, string email, string displayName, UserRole role, CancellationToken cancellationToken);
    Task AddAsync(TrustedRecipient recipient, CancellationToken cancellationToken);
    Task<IReadOnlyList<TrustedRecipient>> GetByUserIdAsync(Guid userId, bool includeRemoved, CancellationToken cancellationToken);
    Task<TrustedRecipient?> GetByIdAsync(Guid trustedRecipientId, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}