using System.Security.Cryptography;
using System.Text;

namespace AegisVault.Api.Domain.Services;

public sealed class AuditHashingService : IAuditHashingService
{
    public string Sha256Hex(string value)
    {
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
    }
}
