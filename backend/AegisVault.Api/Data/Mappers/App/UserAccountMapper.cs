using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Data.UnitOfWork;
using AegisVault.Api.Domain.Entities.App;
using Microsoft.EntityFrameworkCore;

namespace AegisVault.Api.Data.Mappers.App;

public class UserAccountMapper : iUserAccountMapper
{
    private readonly AppDbContext _context;

    public UserAccountMapper(AppDbContext context)
    {
        _context = context;
    }

    // --- Implementation of iUserAccountReadMapper ---
    public async Task<UserAccount?> FindByUsernameAsync(string username)
    {
        return await _context.UserAccounts
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Email == username);
    }

    public async Task<UserAccount?> FindByIdAsync(Guid userId)
    {
        return await _context.UserAccounts
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.UserId == userId);
    }

    public async Task<IReadOnlyList<UserAccount>> GetAllAsync()
    {
        return await _context.UserAccounts
            .AsNoTracking()
            .ToListAsync();
    }

    // --- Implementation of iUserAccountWriteMapper ---
    public async Task<bool> InsertAsync(UserAccount user)
    {
        await _context.UserAccounts.AddAsync(user);
        return await _context.SaveChangesAsync() > 0;
    }

    public async Task<bool> UpdateAsync(UserAccount user)
    {
        _context.UserAccounts.Update(user);
        return await _context.SaveChangesAsync() > 0;
    }

    public async Task<bool> DeleteAsync(Guid userId)
    {
        var user = await _context.UserAccounts.FindAsync(userId);
        if (user == null) return false;

        _context.UserAccounts.Remove(user);
        return await _context.SaveChangesAsync() > 0;
    }
}