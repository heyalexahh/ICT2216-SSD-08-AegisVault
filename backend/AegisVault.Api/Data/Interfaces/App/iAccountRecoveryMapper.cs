using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Api.Data.Interfaces.App;

public interface iAccountRecoveryMapper
{
    Task<RecoveryCode?> FindRecoveryCodeAsync(string codeHash);
    Task InsertRecoveryCodeAsync(RecoveryCode code);
    Task InsertRecoveryCodesAsync(IEnumerable<RecoveryCode> codes);
    Task UpdateRecoveryCodeStatusAsync(Guid recoveryCodeId, bool isConsumed);
    // recovery codes are bcrypt now, so there's no lookup-by-hash - callers pull the active rows and
    // BCrypt.Verify each one
    Task<List<RecoveryCode>> FindActiveBackupCodesAsync(Guid userId);
    Task<List<RecoveryCode>> FindActiveEmailOtpCodesAsync(Guid userId);
    Task DeleteActiveBackupCodesAsync(Guid userId);
    // marks a code consumed only if it wasn't already, in one statement. returns whether this call
    // was the one that consumed it, so a code can't be spent twice by two racing requests.
    Task<bool> TryConsumeRecoveryCodeAsync(Guid recoveryCodeId);
}