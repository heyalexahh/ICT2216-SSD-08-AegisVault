using System.Reflection;
using AegisVault.Api.Data.Interfaces.Audit;
using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Entities.Audit;
using AegisVault.Api.Domain.Entities.App;
using Xunit;

namespace AegisVault.Tests;

public class AlexFeatureContractTests
{
    [Fact]
    public void NotificationChannelSupportsWebAndEmail()
    {
        Assert.True(Enum.IsDefined(typeof(NotificationChannel), nameof(NotificationChannel.WEB)));
        Assert.True(Enum.IsDefined(typeof(NotificationChannel), nameof(NotificationChannel.EMAIL)));
    }

    [Fact]
    public void NotificationEntitySupportsDeliveryFailureTimestamp()
    {
        var notification = new Notification
        {
            NotificationId = Guid.NewGuid(),
            UserId = Guid.NewGuid(),
            EventType = NotificationEventType.HIGH_RISK_TRANSACTION,
            Channel = NotificationChannel.EMAIL,
            Title = "High-risk transaction detected",
            MaskedMessage = "A high-risk transaction requires review.",
            DeliveryStatus = DeliveryStatus.FAILED,
            RetryCount = 1,
            CreatedAt = DateTimeOffset.UtcNow,
            FailedAt = DateTimeOffset.UtcNow
        };

        Assert.NotNull(notification.FailedAt);
        Assert.Equal(DeliveryStatus.FAILED, notification.DeliveryStatus);
    }

    [Fact]
    public void AuditLogEntitySupportsD2SecurityMetadata()
    {
        var auditLog = new AuditLog
        {
            AuditLogId = Guid.NewGuid(),
            SequenceNo = 42,
            ActorId = Guid.NewGuid(),
            ActorRole = "AUDITOR",
            EventType = AuditEventType.AUDIT_LOG_VIEWED,
            Severity = AuditSeverity.LOW,
            TargetType = AuditTargetType.AUDIT_LOG,
            EventSummary = "Audit log viewed",
            PayloadHash = new string('a', 64),
            SourceIpHash = new string('b', 64),
            UserAgentHash = new string('c', 64),
            PreviousHash = new string('d', 64),
            EntryHash = new string('e', 64),
            Ed25519Signature = [1, 2, 3],
            SigningKeyId = "audit-key-2026-01",
            TimestampUtc = DateTimeOffset.UtcNow
        };

        Assert.Equal(42, auditLog.SequenceNo);
        Assert.Equal("audit-key-2026-01", auditLog.SigningKeyId);
        Assert.Equal(64, auditLog.EntryHash.Length);
    }

    [Theory]
<<<<<<< HEAD
    [InlineData(typeof(iNotificationMapper), 7)]
    [InlineData(typeof(iAuditLogMapper), 5)]
    [InlineData(typeof(iAuditAnchorMapper), 3)]
    [InlineData(typeof(iAuditExportMapper), 4)]
    [InlineData(typeof(iAuditVerificationMapper), 3)]
=======
    [InlineData(typeof(INotificationMapper), 7)]
    [InlineData(typeof(IAuditLogMapper), 5)]
    [InlineData(typeof(IAuditAnchorMapper), 3)]
    [InlineData(typeof(IAuditExportMapper), 4)]
    [InlineData(typeof(IAuditVerificationMapper), 3)]
>>>>>>> origin/dev
    public void AlexMapperInterfacesExposeMeaningfulOperations(Type mapperType, int minimumMethodCount)
    {
        var methods = mapperType.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);

        Assert.True(methods.Length >= minimumMethodCount, $"{mapperType.Name} exposes only {methods.Length} methods.");
    }

    [Fact]
    public void AuditVerificationResultIncludesFailureStates()
    {
        Assert.True(Enum.IsDefined(typeof(AuditVerificationResult), nameof(AuditVerificationResult.VALID)));
        Assert.True(Enum.IsDefined(typeof(AuditVerificationResult), nameof(AuditVerificationResult.INVALID_HASH)));
        Assert.True(Enum.IsDefined(typeof(AuditVerificationResult), nameof(AuditVerificationResult.INVALID_SIGNATURE)));
        Assert.True(Enum.IsDefined(typeof(AuditVerificationResult), nameof(AuditVerificationResult.BROKEN_PREVIOUS_HASH)));
        Assert.True(Enum.IsDefined(typeof(AuditVerificationResult), nameof(AuditVerificationResult.MISSING_SEQUENCE)));
        Assert.True(Enum.IsDefined(typeof(AuditVerificationResult), nameof(AuditVerificationResult.INVALID_ANCHOR)));
    }
}
