namespace AegisVault.Api.Domain.Services;

// SFR-1.3: checks a candidate password against the Have I Been Pwned "Pwned Passwords"
// breach corpus using the k-anonymity range API. Only the first 5 hex chars of the SHA-1
// hash ever leave the server, so neither the password nor its full hash is transmitted.
// No API key required.
public interface iPwnedPasswordClient
{
    // True when the password appears in a known breach. On network/API failure this returns
    // false (fail-open on availability) so an HIBP outage can't block all sign-ups — the
    // complexity rules and static denylist still gate the password as a floor.
    Task<bool> IsPwnedAsync(string password, CancellationToken cancellationToken = default);
}
