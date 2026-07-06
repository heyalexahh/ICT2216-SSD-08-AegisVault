namespace AegisVault.Api.Domain.Services;

// Seam for outbound transactional email. Mirrors the block-explorer / Etherscan-client
// pattern used elsewhere so the class diagram shows one interface per external boundary and
// one concrete implementation per provider (SES today; another provider tomorrow would ship
// a second implementation and swap the DI registration).
public interface INotificationEmailClient
{
    // Sends the 6-digit account-recovery code. Exceptions inside the transport (SMTP handshake,
    // auth, network) are the implementer's problem; the caller should not learn whether delivery
    // succeeded, otherwise it becomes a channel for user enumeration.
    Task SendPasswordResetCodeAsync(string toEmail, string code, CancellationToken cancellationToken = default);
}
