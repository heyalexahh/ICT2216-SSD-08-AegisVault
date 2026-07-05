using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Api.Data.Interfaces.App;

public interface IAccountRecoveryMapper
{
    Task<RecoveryCode?> FindRecoveryCodeAsync(string codeHash);
    Task InsertRecoveryCodeAsync(RecoveryCode code);
    Task InsertRecoveryCodesAsync(IEnumerable<RecoveryCode> codes);
    Task UpdateRecoveryCodeStatusAsync(Guid recoveryCodeId, bool isConsumed);
    // Backup codes use bcrypt (per spec) which is non-deterministic, so we cannot look up by
    // hash the way the email-OTP flow does. Callers enumerate a user's active backup codes and
    // BCrypt.Verify each one against the submitted plaintext.
    Task<List<RecoveryCode>> FindActiveBackupCodesAsync(Guid userId);
    Task DeleteActiveBackupCodesAsync(Guid userId);
}