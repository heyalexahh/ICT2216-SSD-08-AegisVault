using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Api.Data.Interfaces.App;

public interface IWalletProfileMapper
{
    Task<bool> UserExistsAsync(Guid userId, CancellationToken cancellationToken);
    Task EnsureUserAccountAsync(Guid userId, string email, string displayName, UserRole role, CancellationToken cancellationToken);
    Task AddAsync(WalletProfile wallet, CancellationToken cancellationToken);
    Task<IReadOnlyList<WalletProfile>> GetByUserIdAsync(Guid userId, bool includeInactive, CancellationToken cancellationToken);
    Task<WalletProfile?> GetByIdAsync(Guid walletProfileId, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}