using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Api.Data.Interfaces.App;

public interface iWalletVerificationMapper
{
    Task AddAsync(WalletVerificationChallenge challenge, CancellationToken cancellationToken);
    Task<WalletVerificationChallenge?> GetLatestPendingAsync(Guid walletProfileId, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}