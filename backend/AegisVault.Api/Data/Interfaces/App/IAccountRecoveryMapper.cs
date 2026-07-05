using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Api.Data.Interfaces.App;

public interface IAccountRecoveryMapper
{
    Task<RecoveryCode?> FindRecoveryCodeAsync(string codeHash);
    Task InsertRecoveryCodeAsync(RecoveryCode code);
    Task UpdateRecoveryCodeStatusAsync(Guid recoveryCodeId, bool isConsumed);
}