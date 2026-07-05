using System.Reflection;
using AegisVault.Api.Controllers;
using AegisVault.Api.Domain.Controls;
using AegisVault.Api.Domain.Entities.Audit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Xunit;

namespace AegisVault.Tests.Domain.Controls;

public class AuditEvidenceExportContractTests
{
    [Fact]
    public void ExportStatusesMatchD2Contract()
    {
        Assert.True(Enum.IsDefined(typeof(AuditExportStatus), nameof(AuditExportStatus.PENDING)));
        Assert.True(Enum.IsDefined(typeof(AuditExportStatus), nameof(AuditExportStatus.READY)));
        Assert.True(Enum.IsDefined(typeof(AuditExportStatus), nameof(AuditExportStatus.FAILED)));
        Assert.True(Enum.IsDefined(typeof(AuditExportStatus), nameof(AuditExportStatus.EXPIRED)));
        Assert.False(Enum.IsDefined(typeof(AuditExportStatus), "COMPLETED"));
    }

    [Fact]
    public void ExportValidationRejectsInvalidDateRange()
    {
        var filter = new AuditExportFilterDto(
            From: DateTimeOffset.Parse("2026-07-01T00:00:00Z"),
            To: DateTimeOffset.Parse("2026-06-01T00:00:00Z"),
            Category: "All",
            Severity: null,
            Format: "JSON",
            Purpose: "Court evidence export",
            CaseRef: "CASE-001");

        var error = Assert.Throws<ArgumentException>(() => AuditEvidenceExportControl.ValidateFilter(filter, requirePurpose: true));
        Assert.Contains("From date", error.Message);
    }

    [Fact]
    public void ExportValidationRejectsUnsafePurposeAndCaseRef()
    {
        var filter = new AuditExportFilterDto(
            From: null,
            To: null,
            Category: "Authentication",
            Severity: "HIGH",
            Format: "JSON",
            Purpose: "Evidence <script>",
            CaseRef: "CASE-001");

        var error = Assert.Throws<ArgumentException>(() => AuditEvidenceExportControl.ValidateFilter(filter, requirePurpose: true));
        Assert.Contains("unsafe", error.Message);
    }

    [Fact]
    public void ExportPackageContainsLogsSignaturesAnchorsAndStableHash()
    {
        var package = new AuditExportPackage(
            new AuditExportManifestDto(
                ExportId: Guid.NewGuid(),
                RequestedByActorId: Guid.NewGuid(),
                RequestedAt: DateTimeOffset.Parse("2026-06-27T08:45:00Z"),
                FilterHash: new string('a', 64),
                FirstSequenceNo: 1,
                LastSequenceNo: 1,
                RecordCount: 1,
                SignatureCount: 1,
                AnchorCount: 1,
                ExportFileHash: null,
                ExportSignature: null,
                DownloadExpiresAt: DateTimeOffset.Parse("2026-07-27T08:45:00Z"),
                Purpose: "Court evidence export",
                CaseRef: "CASE-001"),
            [
                new AuditExportLogDto(
                    SequenceNo: 1,
                    ActorId: Guid.NewGuid(),
                    ActorRole: "AUDITOR",
                    EventType: "AUDIT_LOG_VIEWED",
                    Severity: "LOW",
                    TargetEntityType: "AUDIT_LOG",
                    TargetEntityId: Guid.NewGuid(),
                    EventSummary: "Audit log viewed.",
                    PayloadHash: new string('b', 64),
                    SourceIpHash: new string('c', 64),
                    UserAgentHash: new string('d', 64),
                    CreatedAt: DateTimeOffset.Parse("2026-06-27T08:00:00Z"),
                    PreviousHash: null,
                    EntryHash: new string('e', 64),
                    Ed25519Signature: Convert.ToBase64String([1, 2, 3, 4]),
                    SigningKeyId: "KEY-2026-001")
            ],
            [
                new AuditExportAnchorDto(
                    AnchorId: Guid.NewGuid(),
                    AnchorHeight: 1,
                    FirstSequenceNo: 1,
                    LastSequenceNo: 1,
                    AuditTipHash: new string('e', 64),
                    PreviousAnchorHash: null,
                    Nonce: 123,
                    DifficultyBits: 18,
                    BlockHash: new string('f', 64),
                    MinedAt: DateTimeOffset.Parse("2026-06-27T09:00:00Z"))
            ],
            new AuditExportVerificationInstructionsDto(
                "Verify hashes.",
                "Hash excludes self-referential fields.",
                "Do not mutate evidence."));

        var hash = AuditEvidenceExportControl.ComputePackageHash(package);
        var packageWithHash = package with { Manifest = package.Manifest with { ExportFileHash = hash } };

        Assert.Single(packageWithHash.AuditLogs);
        Assert.Single(packageWithHash.Anchors);
        Assert.False(string.IsNullOrWhiteSpace(packageWithHash.AuditLogs[0].Ed25519Signature));
        Assert.Equal(hash, AuditEvidenceExportControl.ComputePackageHash(packageWithHash));
    }

    [Fact]
    public void ExportEndpointsAreAuditorOnly()
    {
        var controllerAuthorize = typeof(AuditController).GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(controllerAuthorize);
        Assert.Equal("AUDITOR", controllerAuthorize!.Roles);

        var exportMethods = typeof(AuditController).GetMethods(BindingFlags.Instance | BindingFlags.Public)
            .Where(method => method.GetCustomAttributes<HttpMethodAttribute>().Any(attribute => attribute.Template?.StartsWith("exports", StringComparison.Ordinal) == true))
            .ToList();

        Assert.NotEmpty(exportMethods);
        Assert.All(exportMethods, method => Assert.Empty(method.GetCustomAttributes<AllowAnonymousAttribute>()));
    }

    [Fact]
    public void ExportRequestAndDownloadAuditEventsExist()
    {
        Assert.True(Enum.IsDefined(typeof(AuditEventType), nameof(AuditEventType.AUDIT_EXPORT_REQUESTED)));
        Assert.True(Enum.IsDefined(typeof(AuditEventType), nameof(AuditEventType.AUDIT_EXPORT_COMPLETED)));
        Assert.True(Enum.IsDefined(typeof(AuditEventType), nameof(AuditEventType.AUDIT_EXPORT_FAILED)));
        Assert.True(Enum.IsDefined(typeof(AuditEventType), nameof(AuditEventType.AUDIT_EXPORT_DOWNLOADED)));
    }
}
