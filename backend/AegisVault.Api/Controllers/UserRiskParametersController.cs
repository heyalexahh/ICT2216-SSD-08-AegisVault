namespace AegisVault.Api.Controllers;

using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using AegisVault.Api.Domain.Controls;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

[ApiController]
public class UserRiskParametersController : ControllerBase
{
    private readonly UserRiskThresholdsControl control;

    public UserRiskParametersController(UserRiskThresholdsControl control)
    {
        this.control = control;
    }

    [HttpGet("/api/risk/system-parameters")]
    public async Task<ActionResult<IReadOnlyList<RiskParameterResponse>>> GetSystemParameters(CancellationToken cancellationToken)
    {
        return Ok(await control.GetSystemParametersAsync(cancellationToken));
    }

    // FR-6.3/6.4 — only an administrator may change system-wide risk parameters, and the acting admin is taken from the verified session, not a client-supplied value (FSR-6.5).
    [Authorize(Roles = "ADMINISTRATOR")]
    [HttpPut("/api/risk/system-parameters")]
    public async Task<ActionResult<IReadOnlyList<RiskParameterResponse>>> UpdateSystemParameters(
        [FromBody] IReadOnlyList<UpdateSystemRiskParameterRequest> request,
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await control.UpdateSystemParametersAsync(GetAdminId(), request, cancellationToken));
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

    [HttpGet("/api/users/{userId:guid}/risk-thresholds")]
    public async Task<ActionResult<UserRiskThresholdResponse>> GetUserThresholds(
        Guid userId,
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await control.GetUserThresholdsAsync(userId, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { error = ex.Message });
        }
    }

    [HttpPut("/api/users/{userId:guid}/risk-thresholds")]
    public async Task<ActionResult<UserRiskThresholdResponse>> UpdateUserThresholds(
        Guid userId,
        [FromBody] IReadOnlyList<UpdateUserRiskThresholdRequest> request,
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await control.UpdateUserThresholdsAsync(userId, request, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    // Resolves the acting admin from the validated session token, same claim as the other controllers.
    private Guid GetAdminId()
    {
        var claim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        return Guid.TryParse(claim, out var id) ? id : Guid.Empty;
    }
}
