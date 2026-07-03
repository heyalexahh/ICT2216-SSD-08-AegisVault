using AegisVault.Api.Domain.Controls;
using Microsoft.AspNetCore.Mvc;

namespace AegisVault.Api.Controllers;

[ApiController]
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
        try
        {
            return Ok(await control.AddTrustedRecipientAsync(request, cancellationToken));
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
        [FromQuery] Guid userId,
        CancellationToken cancellationToken)
    {
        return Ok(await control.GetTrustedRecipientsAsync(userId, cancellationToken));
    }

    [HttpPut("/api/recipients/{recipientId:guid}")]
    public async Task<ActionResult<TrustedRecipientResponse>> EditTrustedRecipient(
        Guid recipientId,
        [FromBody] UpdateTrustedRecipientRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await control.EditTrustedRecipientAsync(recipientId, request, cancellationToken));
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
        try
        {
            return Ok(await control.RemoveTrustedRecipientAsync(recipientId, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { error = ex.Message });
        }
    }
}
