using System.Security.Cryptography;
using System.Text;

namespace AegisVault.Api.Domain.Services;

<<<<<<< HEAD
public sealed class AuditHashingService : iAuditHashingService
=======
public sealed class AuditHashingService : IAuditHashingService
>>>>>>> origin/dev
{
    public string Sha256Hex(string value)
    {
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
    }
}
