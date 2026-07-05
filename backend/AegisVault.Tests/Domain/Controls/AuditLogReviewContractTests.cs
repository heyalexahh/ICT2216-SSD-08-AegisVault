using AegisVault.Api.Controllers;
using AegisVault.Api.Domain.Entities.Audit;
using Microsoft.AspNetCore.Authorization;
using System.Reflection;
using Xunit;

namespace AegisVault.Tests.Domain.Controls;

public class AuditLogReviewContractTests
{
    [Fact]
    public void AuditControllerIsAuditorOnly()
    {
        var authorize = Assert.Single(typeof(AuditController).GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true).Cast<AuthorizeAttribute>());

        Assert.Equal("AUDITOR", authorize.Roles);
    }

    [Fact]
    public void AuditLogReviewStoresReviewMetadataSeparately()
    {
        var review = new AuditLogReview
        {
            ReviewId = Guid.NewGuid(),
            AuditLogId = Guid.NewGuid(),
            ReviewedByAuditorId = Guid.NewGuid(),
            ReviewedAt = DateTimeOffset.UtcNow,
            ReviewStatus = "REVIEWED",
            Notes = "Reviewed during audit sampling."
        };

        Assert.NotEqual(Guid.Empty, review.AuditLogId);
        Assert.NotEqual(Guid.Empty, review.ReviewedByAuditorId);
        Assert.Equal("REVIEWED", review.ReviewStatus);
        Assert.DoesNotContain(nameof(AuditLog.EntryHash), typeof(AuditLogReview).GetProperties().Select(property => property.Name));
        Assert.DoesNotContain(nameof(AuditLog.Ed25519Signature), typeof(AuditLogReview).GetProperties().Select(property => property.Name));
    }

    [Fact]
    public void AuditLogDetailResponseSeparatesIntegrityAndReviewState()
    {
        var properties = typeof(AuditEventResponse).GetProperties().Select(property => property.Name).ToHashSet();

        Assert.Contains(nameof(AuditEventResponse.LatestIntegrityVerificationResult), properties);
        Assert.Contains(nameof(AuditEventResponse.ReviewStatus), properties);
        Assert.Contains(nameof(AuditEventResponse.ReviewedAt), properties);
    }

    [Theory]
    [InlineData("90000000-0000-0000-0000-000000000420")]
    [InlineData("000000000420")]
    [InlineData("1056")]
    [InlineData("Audit #1056")]
    [InlineData("ACCOUNT_LOCKOUT")]
    [InlineData("Authentication")]
    [InlineData("User Account")]
    [InlineData("High")]
    [InlineData("Successful")]
    [InlineData("Verified")]
    public void AuditLogSearchMatchesExpectedFields(string search)
    {
        var response = new AuditEventResponse(
            Id: "90000000-0000-0000-0000-000000000420",
            Sequence: 1056,
            Timestamp: "2026-06-27 11:42:00",
            Actor: "USR-0x4f2a",
            Role: "User",
            EventType: "ACCOUNT_LOCKOUT",
            Category: "Authentication",
            Target: "User Account",
            Severity: "High",
            Result: "Successful",
            Chain: "Verified",
            Review: "Unreviewed",
            PreviousHash: "prev",
            EntryHash: "entry",
            EventSummary: "Account lockout event.",
            TargetEntityType: "USER_ACCOUNT",
            TargetEntityId: Guid.Parse("11111111-1111-1111-1111-111111111111"),
            SignatureStatus: "Stored",
            SigningKeyId: "audit-key-2026-01",
            AnchorReference: "ANC-001",
            LatestIntegrityVerificationResult: "VALID",
            ReviewStatus: "UNREVIEWED",
            ReviewedAt: null);
        var method = typeof(AuditController).GetMethod("AuditEventMatchesSearch", BindingFlags.NonPublic | BindingFlags.Static);

        var matches = Assert.IsType<bool>(method!.Invoke(null, [response, search]));

        Assert.True(matches);
    }

    [Fact]
    public void AuditLogListResponseIncludesPaginationMetadata()
    {
        var response = new AuditLogListResponse([], 157, 2, 10);

        Assert.Equal(157, response.Total);
        Assert.Equal(2, response.Page);
        Assert.Equal(10, response.PageSize);
    }
}
