namespace AegisVault.Api.Domain.Services;

public interface iAuditSigningService
{
    string SigningKeyId { get; }
    byte[] Sign(string entryHash);
    bool Verify(string entryHash, byte[] signature, string signingKeyId);
}
