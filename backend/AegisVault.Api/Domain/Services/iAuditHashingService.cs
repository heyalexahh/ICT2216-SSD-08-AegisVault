namespace AegisVault.Api.Domain.Services;

public interface iAuditHashingService
{
    string Sha256Hex(string value);
}
