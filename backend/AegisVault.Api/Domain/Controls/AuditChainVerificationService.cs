using System.Security.Cryptography;
using System.Text;
using AegisVault.Api.Domain.Entities.Audit;

namespace AegisVault.Api.Domain.Controls;

public class AuditChainVerificationService
{
    private readonly AuditCanonicalizationService canonicalization;

    public AuditChainVerificationService(AuditCanonicalizationService canonicalization)
    {
        this.canonicalization = canonicalization;
    }

    public AuditChainVerificationOutcome Verify(
        long? firstSequenceNo,
        long? lastSequenceNo,
        string emptyRangeDescription,
        IReadOnlyList<AuditLog> rows,
        IReadOnlyList<AuditAnchor> anchors)
    {
        if (firstSequenceNo is null || lastSequenceNo is null || rows.Count == 0)
        {
            return new AuditChainVerificationOutcome(AuditVerificationResult.INCOMPLETE_RANGE, null, emptyRangeDescription);
        }

        var expectedCount = lastSequenceNo.Value - firstSequenceNo.Value + 1;
        if (rows.Count != expectedCount)
        {
            var missing = FindMissingSequence(firstSequenceNo.Value, lastSequenceNo.Value, rows);
            return new AuditChainVerificationOutcome(AuditVerificationResult.MISSING_SEQUENCE, missing, "Audit sequence range is incomplete.");
        }

        for (var index = 0; index < rows.Count; index++)
        {
            var row = rows[index];
            var expectedSequence = firstSequenceNo.Value + index;
            if (row.SequenceNo != expectedSequence)
            {
                return new AuditChainVerificationOutcome(AuditVerificationResult.MISSING_SEQUENCE, expectedSequence, "Audit sequence order is not contiguous.");
            }

            if (index > 0 && !FixedEquals(row.PreviousHash, rows[index - 1].EntryHash))
            {
                return new AuditChainVerificationOutcome(AuditVerificationResult.BROKEN_PREVIOUS_HASH, row.SequenceNo, "Previous hash does not match the previous entry hash.");
            }

            if (!FixedEquals(row.EntryHash, canonicalization.ComputeEntryHash(row)))
            {
                return new AuditChainVerificationOutcome(AuditVerificationResult.INVALID_HASH, row.SequenceNo, "Entry hash does not match the canonical audit entry payload.");
            }

            if (!canonicalization.VerifyDevelopmentSignature(row))
            {
                return new AuditChainVerificationOutcome(AuditVerificationResult.INVALID_SIGNATURE, row.SequenceNo, "Entry signature could not be validated for the signing key.");
            }
        }

        foreach (var anchor in anchors)
        {
            var anchorCheck = VerifyAnchor(anchor, rows);
            if (anchorCheck is not null) return anchorCheck;
        }

        return new AuditChainVerificationOutcome(AuditVerificationResult.VALID, null, "Audit chain integrity confirmed.");
    }

    private AuditChainVerificationOutcome? VerifyAnchor(AuditAnchor anchor, IReadOnlyList<AuditLog> rows)
    {
        if (anchor.FirstSequenceNo > anchor.LastSequenceNo)
        {
            return new AuditChainVerificationOutcome(AuditVerificationResult.INVALID_ANCHOR, anchor.FirstSequenceNo, "Anchor range is invalid.");
        }

        var coveredRows = rows.Where(row => row.SequenceNo >= anchor.FirstSequenceNo && row.SequenceNo <= anchor.LastSequenceNo).ToList();
        if (coveredRows.Count == 0) return null;
        if (coveredRows.Any(row => row.AnchorId != anchor.AnchorId))
        {
            return new AuditChainVerificationOutcome(AuditVerificationResult.INVALID_ANCHOR, coveredRows.First(row => row.AnchorId != anchor.AnchorId).SequenceNo, "Anchored audit row points to an unexpected anchor.");
        }

        if (!FixedEquals(anchor.AuditTipHash, coveredRows.Last().EntryHash))
        {
            return new AuditChainVerificationOutcome(AuditVerificationResult.INVALID_ANCHOR, anchor.LastSequenceNo, "Anchor tip hash does not match the final covered audit entry.");
        }

        var root = canonicalization.ComputeAnchorRootHash(coveredRows);
        if (!FixedEquals(anchor.AnchorRootHash, root))
        {
            return new AuditChainVerificationOutcome(AuditVerificationResult.INVALID_ANCHOR, anchor.FirstSequenceNo, "Anchor root hash does not match covered audit entries.");
        }

        var expectedAnchorHash = canonicalization.ComputeAnchorHash(anchor);
        return FixedEquals(anchor.AnchorHash, expectedAnchorHash)
            ? null
            : new AuditChainVerificationOutcome(AuditVerificationResult.INVALID_ANCHOR, anchor.FirstSequenceNo, "Anchor hash does not match canonical anchor payload.");
    }

    private static long FindMissingSequence(long first, long last, IReadOnlyList<AuditLog> rows)
    {
        var existing = rows.Select(row => row.SequenceNo).ToHashSet();
        for (var sequence = first; sequence <= last; sequence++)
        {
            if (!existing.Contains(sequence)) return sequence;
        }

        return first;
    }

    private static bool FixedEquals(string? left, string? right)
    {
        if (string.IsNullOrWhiteSpace(left) || string.IsNullOrWhiteSpace(right)) return false;
        var leftBytes = Encoding.UTF8.GetBytes(left.Trim().ToLowerInvariant());
        var rightBytes = Encoding.UTF8.GetBytes(right.Trim().ToLowerInvariant());
        return leftBytes.Length == rightBytes.Length && CryptographicOperations.FixedTimeEquals(leftBytes, rightBytes);
    }
}

public sealed record AuditChainVerificationOutcome(AuditVerificationResult Result, long? FailedSequenceNo, string Remarks);
