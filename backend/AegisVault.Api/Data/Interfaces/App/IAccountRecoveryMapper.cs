using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Api.Data.Interfaces.App;

public interface iAccountRecoveryMapper
{
    Task<RecoveryCode?> FindRecoveryCodeAsync(string codeHash);
    Task InsertRecoveryCodeAsync(RecoveryCode code);
    Task InsertRecoveryCodesAsync(IEnumerable<RecoveryCode> codes);
    Task UpdateRecoveryCodeStatusAsync(Guid recoveryCodeId, bool isConsumed);
    // backup codes are bcrypt so there's no lookup-by-hash, callers have to
    // BCrypt.Verify each active code
    Task<List<RecoveryCode>> FindActiveBackupCodesAsync(Guid userId);
    Task DeleteActiveBackupCodesAsync(Guid userId);
}