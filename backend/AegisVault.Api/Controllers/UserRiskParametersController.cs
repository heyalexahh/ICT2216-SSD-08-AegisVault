namespace AegisVault.Api.Controllers;

using AegisVault.Api.Domain.Controls;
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

    [HttpPut("/api/risk/system-parameters")]
    public async Task<ActionResult<IReadOnlyList<RiskParameterResponse>>> UpdateSystemParameters(
        [FromQuery] Guid adminUserId,
        [FromBody] IReadOnlyList<UpdateSystemRiskParameterRequest> request,
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await control.UpdateSystemParametersAsync(adminUserId, request, cancellationToken));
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

}
