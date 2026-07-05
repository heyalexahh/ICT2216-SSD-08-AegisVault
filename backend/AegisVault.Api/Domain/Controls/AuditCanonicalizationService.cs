using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using AegisVault.Api.Domain.Entities.Audit;

namespace AegisVault.Api.Domain.Controls;

public class AuditCanonicalizationService
{
    public const string NullToken = "<NULL>";
    public const string Version = "AEGIS-AUDIT-V1";
    public const string DevelopmentSigningKeyId = "DEV-AUDIT-SEED-KEY-2026-001";
    private const string DevelopmentSignatureDomain = "AegisVault development audit seed signature v1";

    public string ComputeEntryHash(AuditLog row)
    {
        return Sha256Hex(BuildEntryPayload(row));
    }

    public bool VerifyDevelopmentSignature(AuditLog row)
    {
        if (!string.Equals(row.SigningKeyId, DevelopmentSigningKeyId, StringComparison.Ordinal))
        {
            return false;
        }

        var expected = ComputeDevelopmentSignature(row.EntryHash, row.SigningKeyId);
        return FixedEquals(row.Ed25519Signature, expected);
    }

    public byte[] ComputeDevelopmentSignature(string entryHash, string signingKeyId)
    {
        var payload = $"{entryHash}|{signingKeyId}|{DevelopmentSignatureDomain}";
        return SHA512.HashData(Encoding.UTF8.GetBytes(payload));
    }

    public string ComputeAnchorRootHash(IEnumerable<AuditLog> rows)
    {
        return Sha256Hex(string.Join('|', rows.Select(row => row.EntryHash.Trim().ToLowerInvariant())));
    }

    public string ComputeAnchorHash(AuditAnchor anchor)
    {
        var canonical = string.Join('|',
            Version,
            FormatNumber(anchor.AnchorHeight),
            FormatNumber(anchor.FirstSequenceNo),
            FormatNumber(anchor.LastSequenceNo),
            FormatText(anchor.AuditTipHash),
            FormatText(anchor.AnchorRootHash),
            FormatText(anchor.PrevAnchorHash),
            FormatNumber(anchor.PowNonce),
            FormatNumber(anchor.DifficultyBits));
        return Sha256Hex(canonical);
    }

    private static string BuildEntryPayload(AuditLog row)
    {
        return string.Join('|',
            Version,
            FormatNumber(row.SequenceNo),
            FormatGuid(row.ActorId),
            FormatText(row.ActorRole),
            FormatText(row.EventType.ToString()),
            FormatText(row.Severity.ToString()),
            FormatText(row.TargetType?.ToString()),
            FormatGuid(row.TargetId),
            FormatText(row.EventSummary),
            FormatText(row.PayloadHash),
            FormatText(row.SourceIpHash),
            FormatText(row.UserAgentHash),
            FormatTimestamp(row.TimestampUtc),
            FormatText(row.PreviousHash));
    }

    private static string FormatGuid(Guid? value)
    {
        return value.HasValue ? value.Value.ToString("D").ToLowerInvariant() : NullToken;
    }

    private static string FormatNumber(long? value)
    {
        return value.HasValue ? value.Value.ToString(CultureInfo.InvariantCulture) : NullToken;
    }

    private static string FormatNumber(int? value)
    {
        return value.HasValue ? value.Value.ToString(CultureInfo.InvariantCulture) : NullToken;
    }

    private static string FormatText(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? NullToken : value.Trim();
    }

    private static string FormatTimestamp(DateTimeOffset value)
    {
        return value.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
    }

    public static string Sha256Hex(string value)
    {
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
    }

    private static bool FixedEquals(byte[] left, byte[] right)
    {
        return left.Length == right.Length && CryptographicOperations.FixedTimeEquals(left, right);
    }
}
