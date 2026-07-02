using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Data.UnitOfWork;
using AegisVault.Api.Domain.Entities.App;
using Microsoft.EntityFrameworkCore;

namespace AegisVault.Api.Data.Mappers.App;

public class AccountRecoveryMapper : IAccountRecoveryMapper
{
    private readonly AppDbContext _context;

    public AccountRecoveryMapper(AppDbContext context)
    {
        _context = context;
    }

    public async Task<RecoveryCode?> FindRecoveryCodeAsync(string codeHash)
    {
        return await _context.RecoveryCodes
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.CodeHash == codeHash);
    }

    public async Task InsertRecoveryCodeAsync(RecoveryCode code)
    {
        await _context.RecoveryCodes.AddAsync(code);
        await _context.SaveChangesAsync();
    }

    public async Task UpdateRecoveryCodeStatusAsync(Guid recoveryCodeId, bool isConsumed)
    {
        var code = await _context.RecoveryCodes.FindAsync(recoveryCodeId);
        if (code != null)
        {
            code.ConsumedAt = isConsumed ? DateTime.UtcNow : (DateTime?)null;
            await _context.SaveChangesAsync();
        }
    }
}