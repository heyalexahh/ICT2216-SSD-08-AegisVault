using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Tests.Fakes;

// In-memory iWalletProfileMapper for WalletControl / WalletVerificationControl tests.
public class FakeWalletProfileMapper : iWalletProfileMapper
{
    public List<WalletProfile> Store { get; } = new();

    public Task<bool> UserExistsAsync(Guid userId, CancellationToken cancellationToken) => Task.FromResult(true);

    public Task EnsureUserAccountAsync(Guid userId, string email, string displayName, UserRole role, CancellationToken cancellationToken) => Task.CompletedTask;

    public Task AddAsync(WalletProfile wallet, CancellationToken cancellationToken)
    {
        Store.Add(wallet);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<WalletProfile>> GetByUserIdAsync(Guid userId, bool includeInactive, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<WalletProfile>>(Store
            .Where(w => w.UserId == userId && (includeInactive || w.IsActive))
            .ToList());

    public Task<WalletProfile?> GetByIdAsync(Guid walletProfileId, CancellationToken cancellationToken)
        => Task.FromResult(Store.FirstOrDefault(w => w.WalletProfileId == walletProfileId));

    public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
