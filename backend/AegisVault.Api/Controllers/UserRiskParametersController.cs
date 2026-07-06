namespace AegisVault.Api.Controllers;

using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using AegisVault.Api.Domain.Controls;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

// FSR-5.4: every endpoint requires authentication; server-side, never client-trusted
[ApiController]
[Authorize]
public class UserRiskParametersController : BaseApiController
{
    private readonly SystemRiskParametersControl systemRiskParametersControl;
    private readonly UserRiskThresholdsControl userRiskThresholdsControl;
    private readonly SystemRiskParametersControl systemRiskParametersControl;
    private readonly UserRiskThresholdsControl userRiskThresholdsControl;

    public UserRiskParametersController(
        SystemRiskParametersControl systemRiskParametersControl,
        UserRiskThresholdsControl userRiskThresholdsControl)
    public UserRiskParametersController(
        SystemRiskParametersControl systemRiskParametersControl,
        UserRiskThresholdsControl userRiskThresholdsControl)
    {
        this.systemRiskParametersControl = systemRiskParametersControl;
        this.userRiskThresholdsControl = userRiskThresholdsControl;
        this.systemRiskParametersControl = systemRiskParametersControl;
        this.userRiskThresholdsControl = userRiskThresholdsControl;
    }

    [HttpGet("/api/risk/system-parameters")]
    public async Task<ActionResult<IReadOnlyList<RiskParameterResponse>>> GetSystemParameters(CancellationToken cancellationToken)
    {
        return Ok(await systemRiskParametersControl.GetSystemParametersAsync(cancellationToken));
        return Ok(await systemRiskParametersControl.GetSystemParametersAsync(cancellationToken));
    }

    // FR-6.3/6.4: admin-only, and the acting admin comes from the session token, not the client (FSR-6.5)
    [Authorize(Roles = "ADMINISTRATOR")]
    [HttpPut("/api/risk/system-parameters")]
    public async Task<ActionResult<IReadOnlyList<RiskParameterResponse>>> UpdateSystemParameters(
        [FromBody] IReadOnlyList<UpdateSystemRiskParameterRequest> request,
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await systemRiskParametersControl.UpdateSystemParametersAsync(GetAdminId(), request, cancellationToken));
            return Ok(await systemRiskParametersControl.UpdateSystemParametersAsync(GetAdminId(), request, cancellationToken));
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

    // SFR-4.7 / FSR-5.4: a user can only read their own thresholds (route id must match the token)
    [HttpGet("/api/users/{userId:guid}/risk-thresholds")]
    public async Task<ActionResult<UserRiskThresholdResponse>> GetUserThresholds(
        Guid userId,
        CancellationToken cancellationToken)
    {
        if (userId != GetUserId()) return Forbid();
        try
        {
            return Ok(await userRiskThresholdsControl.GetUserThresholdsAsync(userId, cancellationToken));
            return Ok(await userRiskThresholdsControl.GetUserThresholdsAsync(userId, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { error = ex.Message });
        }
    }

    // SFR-4.7 / FSR-5.4: a user can only change their own thresholds
    [HttpPut("/api/users/{userId:guid}/risk-thresholds")]
    public async Task<ActionResult<UserRiskThresholdResponse>> UpdateUserThresholds(
        Guid userId,
        [FromBody] IReadOnlyList<UpdateUserRiskThresholdRequest> request,
        CancellationToken cancellationToken)
    {
        if (userId != GetUserId()) return Forbid();
        try
        {
            return Ok(await userRiskThresholdsControl.UpdateUserThresholdsAsync(userId, request, cancellationToken));
            return Ok(await userRiskThresholdsControl.UpdateUserThresholdsAsync(userId, request, cancellationToken));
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

    // BaseApiController does the claim lookup; both names return the caller's user id
    private Guid GetAdminId() => GetUserId();

    private Guid GetUserId() => GetAuthenticatedUserId() ?? Guid.Empty;
}
