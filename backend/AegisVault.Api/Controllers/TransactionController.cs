using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using AegisVault.Api.Domain.Controls;
using AegisVault.Api.Domain.Entities.App;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AegisVault.Api.Controllers;

[ApiController]
[Authorize]
public class TransactionController : ControllerBase
{
    private readonly TransactionControl transactionControl;
    private readonly TransactionApprovalsControl approvalsControl;

    public TransactionController(
        TransactionControl transactionControl,
        TransactionApprovalsControl approvalsControl)
    {
        this.transactionControl = transactionControl;
        this.approvalsControl = approvalsControl;
    }

    // FR-4.1 / FR-4.2 / FR-4.3
    [HttpPost("/api/transactions")]
    public async Task<ActionResult<TransactionResponse>> SubmitTransaction(
        [FromBody] SubmitTransactionRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null) return Unauthorized();
        try
        {
            return Ok(await transactionControl.SubmitTransactionAsync(userId.Value, request, cancellationToken));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { error = ex.Message });
        }
    }

    [HttpGet("/api/transactions/{transactionId:guid}")]
    public async Task<ActionResult<TransactionResponse>> GetTransaction(
        Guid transactionId,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null) return Unauthorized();
        try
        {
            return Ok(await transactionControl.GetTransactionAsync(userId.Value, transactionId, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { error = ex.Message });
        }
    }

    // FR-5.1: filter by wallet, date range, status, risk class
    [HttpGet("/api/transactions")]
    public async Task<ActionResult<IReadOnlyList<TransactionResponse>>> GetTransactionHistory(
        [FromQuery] Guid? walletProfileId,
        [FromQuery] DateTimeOffset? fromDate,
        [FromQuery] DateTimeOffset? toDate,
        [FromQuery] TransactionStatus? statusFilter,
        [FromQuery] RiskLevel? riskLevel,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null) return Unauthorized();

        var query = new TransactionHistoryQuery(walletProfileId, fromDate, toDate, statusFilter, riskLevel);
        return Ok(await transactionControl.GetTransactionHistoryAsync(userId.Value, query, cancellationToken));
    }

    // FR-4.4
    [HttpPost("/api/transactions/{transactionId:guid}/approve")]
    public async Task<ActionResult<TransactionApprovalResponse>> ApproveTransaction(
        Guid transactionId,
        [FromBody] ApproveTransactionRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null) return Unauthorized();
        try
        {
            return Ok(await approvalsControl.ApproveTransactionAsync(userId.Value, transactionId, request, cancellationToken));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { error = ex.Message });
        }
    }

    [HttpPost("/api/transactions/{transactionId:guid}/reject")]
    public async Task<ActionResult<TransactionApprovalResponse>> RejectTransaction(
        Guid transactionId,
        [FromBody] RejectTransactionRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null) return Unauthorized();
        try
        {
            return Ok(await approvalsControl.RejectTransactionAsync(userId.Value, transactionId, request, cancellationToken));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { error = ex.Message });
        }
    }

    private Guid? GetUserId()
    {
        var claim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        return Guid.TryParse(claim, out var userId) ? userId : null;
    }
}
