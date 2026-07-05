using AegisVault.Api.Domain.Entities.App;

namespace AegisVault.Api.Domain.Controls;

public sealed record SubmitTransactionRequest(
    Guid WalletProfileId,
    decimal Amount,
    NetworkType NetworkType,
    string? TransactionHash,
    string? RecipientAddress,
    DateTimeOffset? TransactionTimestamp);

public sealed record TransactionHistoryQuery(
    Guid? WalletProfileId,
    DateTimeOffset? FromDate,
    DateTimeOffset? ToDate,
    TransactionStatus? RiskFilter);

public sealed record TransactionResponse(
    Guid TransactionId,
    Guid WalletProfileId,
    decimal Amount,
    NetworkType NetworkType,
    string? TransactionHash,
    DateTimeOffset? TransactionTimestamp,
    TransactionStatus TransactionStatus,
    RiskLevel? RiskLevel,
    decimal? RiskScore,
    Guid? PendingReauthChallengeId);

public sealed record ApproveTransactionRequest(
    Guid? ReauthChallengeId,
    string? ReauthToken,
    string? ApprovalSignatureHash,
    string? Remarks);

public sealed record TransactionApprovalResponse(
    Guid ApprovalId,
    Guid TransactionId,
    Guid ApprovedByUserId,
    ApprovalStatus ApprovalStatus,
    DateTimeOffset? ApprovedAt,
    string? Remarks);
