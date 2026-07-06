namespace AegisVault.Api.Domain.Services;

public interface IAuditHashingService
{
    string Sha256Hex(string value);
}
