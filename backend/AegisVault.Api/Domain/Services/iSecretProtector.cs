namespace AegisVault.Api.Domain.Services;

// AES-256-GCM protection for secrets at rest (TOTP shared secrets, audit signing key).
// FSR-1.3 / NFSR-5.2.
public interface iSecretProtector
{
    string Protect(string plaintext);
    string Unprotect(string protectedValue);
}
