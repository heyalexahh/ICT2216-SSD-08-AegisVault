using AegisVault.Api.Domain.Controls;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AegisVault.Api.Controllers;

[ApiController]
[Authorize(Roles = "USER")]
public class TrustedRecipientsController : BaseApiController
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
        var userId = GetAuthenticatedUserId();
        if (userId is null) return Unauthorized();
        try
        {
            return Ok(await control.AddTrustedRecipientAsync(userId.Value, request, cancellationToken));
        }
        catch (RateLimitExceededException ex)
        {
            return StatusCode(StatusCodes.Status429TooManyRequests, new { error = ex.Message });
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
        var userId = GetAuthenticatedUserId();
        if (userId is null) return Unauthorized();
        return Ok(await control.GetTrustedRecipientsAsync(userId.Value, cancellationToken));
    }

    [HttpPut("/api/recipients/{recipientId:guid}")]
    public async Task<ActionResult<TrustedRecipientResponse>> EditTrustedRecipient(
        Guid recipientId,
        [FromBody] UpdateTrustedRecipientRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetAuthenticatedUserId();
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
        var userId = GetAuthenticatedUserId();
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

}