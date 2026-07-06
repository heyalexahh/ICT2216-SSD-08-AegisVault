using System;
using System.Threading.Tasks;
using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Entities.App;
using BCrypt.Net;

namespace AegisVault.Api.Services.App
{
    public class UserAccountControl
    {
        private readonly iUserAccountMapper _userAccountMapper;
        // private readonly IAuditLog _auditLog; // To be injected later

        public UserAccountControl(iUserAccountMapper userAccountMapper /*, IAuditLog auditLog */)
        {
            _userAccountMapper = userAccountMapper;
            // _auditLog = auditLog;
        }

        // UML: CreateUserAccount()
        public async Task<UserAccount> CreateUserAccountAsync(string email, string displayName, string password)
        {
            var existingUser = await _userAccountMapper.FindByUsernameAsync(email);
            if (existingUser != null)
            {
                throw new InvalidOperationException("A user with this email already exists.");
            }

            string passwordHash = BCrypt.Net.BCrypt.HashPassword(password, AuthenticationControl.BcryptWorkFactor);

            var userAccount = new UserAccount
            {
                UserId = Guid.NewGuid(),
                Email = email,
                DisplayName = displayName,
                Role = UserRole.USER,
                // SFR-1.4: stays PENDING_VERIFICATION until VerifyTotpAsync proves a TOTP code
                AccountStatus = AccountStatus.PENDING_VERIFICATION,
                CreatedAt = DateTimeOffset.UtcNow,
                UpdatedAt = DateTimeOffset.UtcNow,
                LastLoginAt = null,
                // EF Core automatically inserts this child entity
                Credentials = new UserCredentials
                {
                    CredentialId = Guid.NewGuid(),
                    PasswordHash = passwordHash,
                    TotpEnabled = false,
                    FailedLoginCount = 0,
                    LockedUntil = null,
                    PasswordChangedAt = DateTimeOffset.UtcNow,
                    TotpRotatedAt = null
                }
            };

            bool inserted = await _userAccountMapper.InsertAsync(userAccount);
            if (!inserted)
            {
                throw new InvalidOperationException("Failed to register user account.");
            }

            // await _auditLog.LogUserRegisteredAsync(userAccount.UserId, email);
            return userAccount;
        }

        public async Task<UserAccount?> GetUserProfileAsync(string email)
        {
            return await _userAccountMapper.FindByUsernameAsync(email);
        }

        // id-based lookup for authenticated endpoints
        public async Task<UserAccount?> GetUserProfileByIdAsync(Guid userId)
        {
            return await _userAccountMapper.FindByIdAsync(userId);
        }

        public async Task<bool> UpdateProfileAsync(string currentEmail, string? newEmail, string? newDisplayName)
        {
            var user = await _userAccountMapper.FindByUsernameAsync(currentEmail);
            if (user == null) return false;

            if (!string.IsNullOrWhiteSpace(newEmail))
            {
                var existingUser = await _userAccountMapper.FindByUsernameAsync(newEmail);
                if (existingUser != null && existingUser.Email != currentEmail)
                {
                    return false; // Email collision, cannot update
                }
                user.Email = newEmail;
            }

            if (!string.IsNullOrWhiteSpace(newDisplayName))
            {
                user.DisplayName = newDisplayName;
            }

            user.UpdatedAt = DateTimeOffset.UtcNow;
            return await _userAccountMapper.UpdateAsync(user);
        }

        // admin only: lock/disable/activate
        public async Task<bool> UpdateAccountStatusAsync(string email, AccountStatus newStatus)
        {
            var user = await _userAccountMapper.FindByUsernameAsync(email);
            if (user == null) return false;

            user.AccountStatus = newStatus;
            user.UpdatedAt = DateTimeOffset.UtcNow;
            return await _userAccountMapper.UpdateAsync(user);
        }

        // called by AuthenticationControl on successful login
        public async Task UpdateLastLoginAsync(string email)
        {
            var user = await _userAccountMapper.FindByUsernameAsync(email);
            if (user != null)
            {
                user.LastLoginAt = DateTimeOffset.UtcNow;
                user.UpdatedAt = DateTimeOffset.UtcNow;
                await _userAccountMapper.UpdateAsync(user);
            }
        }
    }
}