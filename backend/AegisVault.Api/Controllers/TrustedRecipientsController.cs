using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using AegisVault.Api.Domain.Controls;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AegisVault.Api.Controllers;

[ApiController]
[Authorize]
public class TrustedRecipientsController : ControllerBase
{
    private readonly TrustedRecipientsControl control;

    public TrustedRecipientsController(TrustedRecipientsControl control)
    {
        this.control = control;
    }

    [HttpPost("/api/recipients")]
    public async Task<ActionResult<TrustedRecipientResponse>> AddTrustedRecipient(
        [FromBody] CreateTrustedRecipientRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null) return Unauthorized();
        try
        {
            return Ok(await control.AddTrustedRecipientAsync(userId.Value, request, cancellationToken));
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

    [HttpGet("/api/recipients")]
    public async Task<ActionResult<IReadOnlyList<TrustedRecipientResponse>>> GetTrustedRecipients(
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null) return Unauthorized();
        return Ok(await control.GetTrustedRecipientsAsync(userId.Value, cancellationToken));
    }

    [HttpPut("/api/recipients/{recipientId:guid}")]
    public async Task<ActionResult<TrustedRecipientResponse>> EditTrustedRecipient(
        Guid recipientId,
        [FromBody] UpdateTrustedRecipientRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null) return Unauthorized();
        try
        {
            return Ok(await control.EditTrustedRecipientAsync(userId.Value, recipientId, request, cancellationToken));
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

    [HttpDelete("/api/recipients/{recipientId:guid}")]
    public async Task<ActionResult<TrustedRecipientResponse>> RemoveTrustedRecipient(
        Guid recipientId,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null) return Unauthorized();
        try
        {
            return Ok(await control.RemoveTrustedRecipientAsync(userId.Value, recipientId, cancellationToken));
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