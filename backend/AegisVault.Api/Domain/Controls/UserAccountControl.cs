using System;
using System.Threading.Tasks;
using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Entities.App;
using BCrypt.Net;

namespace AegisVault.Api.Services.App
{
    public class UserAccountControl
    {
        private readonly IUserAccountMapper _userAccountMapper;
        // private readonly IAuditLog _auditLog; // To be injected later

        public UserAccountControl(IUserAccountMapper userAccountMapper /*, IAuditLog auditLog */)
        {
            _userAccountMapper = userAccountMapper;
            // _auditLog = auditLog;
        }

        // UML: CreateUserAccount()
        public async Task<UserAccount> CreateUserAccountAsync(string email, string displayName, string password)
        {
            // 1. Check if user with this email already exists
            var existingUser = await _userAccountMapper.FindByUsernameAsync(email);
            if (existingUser != null)
            {
                throw new InvalidOperationException("A user with this email already exists.");
            }

            // 2. Hash the password securely using BCrypt
            string passwordHash = BCrypt.Net.BCrypt.HashPassword(password);

            // 3. Create the UserAccount and associated UserCredentials
            var userAccount = new UserAccount
            {
                UserId = Guid.NewGuid(),
                Email = email,
                DisplayName = displayName,
                Role = UserRole.USER,
                // SFR-1.4: account is not activated until the user successfully verifies a TOTP
                // code. VerifyTotpAsync flips this to ACTIVE alongside TotpEnabled=true.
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

        // Retrieve a user's profile details using their Email
        public async Task<UserAccount?> GetUserProfileAsync(string email)
        {
            return await _userAccountMapper.FindByUsernameAsync(email);
        }

        // Retrieve a user's profile details using their UserId (used by authenticated endpoints).
        public async Task<UserAccount?> GetUserProfileByIdAsync(Guid userId)
        {
            return await _userAccountMapper.FindByIdAsync(userId);
        }

        // Update basic profile information using the current email to find the user
        public async Task<bool> UpdateProfileAsync(string currentEmail, string? newEmail, string? newDisplayName)
        {
            var user = await _userAccountMapper.FindByUsernameAsync(currentEmail);
            if (user == null) return false;

            if (!string.IsNullOrWhiteSpace(newEmail))
            {
                // Ensure the new email isn't taken by another user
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

        // Admin function: Update the account status (Lock, Disable, Activate)
        public async Task<bool> UpdateAccountStatusAsync(string email, AccountStatus newStatus)
        {
            var user = await _userAccountMapper.FindByUsernameAsync(email);
            if (user == null) return false;

            user.AccountStatus = newStatus;
            user.UpdatedAt = DateTimeOffset.UtcNow;
            return await _userAccountMapper.UpdateAsync(user);
        }

        // Helper called by AuthenticationControl upon a successful login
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