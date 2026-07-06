using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Tests.Fakes;

// In-memory iAccountRecoveryMapper. EMAIL_OTP codes are looked up by SHA-256 hash; backup codes are
// bcrypt so callers enumerate active rows and BCrypt.Verify each.
public class FakeAccountRecoveryMapper : iAccountRecoveryMapper
{
    public List<RecoveryCode> Store { get; } = new();

    public Task<RecoveryCode?> FindRecoveryCodeAsync(string codeHash)
        => Task.FromResult(Store.FirstOrDefault(c => c.CodeType == RecoveryCodeType.EMAIL_OTP && c.CodeHash == codeHash));

    public Task InsertRecoveryCodeAsync(RecoveryCode code)
    {
        Store.Add(code);
        return Task.CompletedTask;
    }

    public Task InsertRecoveryCodesAsync(IEnumerable<RecoveryCode> codes)
    {
        Store.AddRange(codes);
        return Task.CompletedTask;
    }

    public Task UpdateRecoveryCodeStatusAsync(Guid recoveryCodeId, bool isConsumed)
    {
        var code = Store.FirstOrDefault(c => c.RecoveryCodeId == recoveryCodeId);
        if (code is not null)
        {
            code.ConsumedAt = isConsumed ? DateTimeOffset.UtcNow : null;
        }
        return Task.CompletedTask;
    }

    public Task<List<RecoveryCode>> FindActiveBackupCodesAsync(Guid userId)
        => Task.FromResult(Store
            .Where(c => c.UserId == userId && c.CodeType == RecoveryCodeType.BACKUP_CODE && c.ConsumedAt == null)
            .ToList());

    public Task<List<RecoveryCode>> FindActiveEmailOtpCodesAsync(Guid userId)
        => Task.FromResult(Store
            .Where(c => c.UserId == userId && c.CodeType == RecoveryCodeType.EMAIL_OTP && c.ConsumedAt == null
                && c.ExpiresAt > DateTimeOffset.UtcNow)
            .ToList());

    public Task<bool> TryConsumeRecoveryCodeAsync(Guid recoveryCodeId)
    {
        var code = Store.FirstOrDefault(c => c.RecoveryCodeId == recoveryCodeId && c.ConsumedAt == null);
        if (code is null) return Task.FromResult(false);
        code.ConsumedAt = DateTimeOffset.UtcNow;
        return Task.FromResult(true);
    }

    public Task DeleteActiveBackupCodesAsync(Guid userId)
    {
        Store.RemoveAll(c => c.UserId == userId && c.CodeType == RecoveryCodeType.BACKUP_CODE && c.ConsumedAt == null);
        return Task.CompletedTask;
    }
}
