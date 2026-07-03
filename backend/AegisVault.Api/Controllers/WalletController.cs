using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using AegisVault.Api.Domain.Controls;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AegisVault.Api.Controllers;

[ApiController]
[Authorize]
public class WalletController : ControllerBase
{
    private readonly WalletControl walletControl;
    private readonly WalletVerificationControl walletVerificationControl;
    private readonly BlockExplorerImportControl blockExplorerImportControl;

    public WalletController(
        WalletControl walletControl,
        WalletVerificationControl walletVerificationControl,
        BlockExplorerImportControl blockExplorerImportControl)
    {
        this.walletControl = walletControl;
        this.walletVerificationControl = walletVerificationControl;
        this.blockExplorerImportControl = blockExplorerImportControl;
    }

    [HttpPost("/api/wallets")]
    public async Task<ActionResult<WalletProfileResponse>> CreateWalletProfile(
        [FromBody] CreateWalletProfileRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null) return Unauthorized();
        try
        {
            return Ok(await walletControl.CreateWalletProfileAsync(userId.Value, request, cancellationToken));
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

    [HttpGet("/api/wallets")]
    public async Task<ActionResult<IReadOnlyList<WalletProfileResponse>>> GetWalletProfiles(
        [FromQuery] bool includeInactive,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null) return Unauthorized();
        return Ok(await walletControl.GetWalletProfilesAsync(userId.Value, includeInactive, cancellationToken));
    }

    [HttpGet("/api/wallets/{walletId:guid}")]
    public async Task<ActionResult<WalletProfileResponse>> GetWalletProfile(
        Guid walletId,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null) return Unauthorized();
        try
        {
            return Ok(await walletControl.GetWalletProfileAsync(userId.Value, walletId, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { error = ex.Message });
        }
    }

    [HttpPut("/api/wallets/{walletId:guid}")]
    public async Task<ActionResult<WalletProfileResponse>> EditWalletProfile(
        Guid walletId,
        [FromBody] UpdateWalletProfileRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null) return Unauthorized();
        try
        {
            return Ok(await walletControl.EditWalletProfileAsync(userId.Value, walletId, request, cancellationToken));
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

    [HttpPatch("/api/wallets/{walletId:guid}/deactivate")]
    public async Task<ActionResult<WalletProfileResponse>> DeactivateWalletProfile(
        Guid walletId,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null) return Unauthorized();
        try
        {
            return Ok(await walletControl.DeactivateWalletProfileAsync(userId.Value, walletId, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { error = ex.Message });
        }
    }

    [HttpPost("/api/wallets/{walletId:guid}/challenge")]
    public async Task<ActionResult<WalletChallengeResponse>> CreateVerificationChallenge(
        Guid walletId,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null) return Unauthorized();
        try
        {
            return Ok(await walletVerificationControl.CreateChallengeAsync(userId.Value, walletId, cancellationToken));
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

    [HttpPost("/api/wallets/{walletId:guid}/verify")]
    public async Task<ActionResult<WalletVerificationResponse>> VerifyWalletOwnership(
        Guid walletId,
        [FromBody] VerifyWalletChallengeRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null) return Unauthorized();
        try
        {
            return Ok(await walletVerificationControl.VerifyChallengeAsync(userId.Value, walletId, request, cancellationToken));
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

    [HttpPost("/api/wallets/{walletId:guid}/import")]
    public async Task<ActionResult<ImportBatchResponse>> CreateImportBatch(
        Guid walletId,
        [FromBody] CreateImportBatchRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null) return Unauthorized();
        try
        {
            return Ok(await blockExplorerImportControl.CreateImportBatchAsync(userId.Value, walletId, request, cancellationToken));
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

    [HttpGet("/api/wallets/{walletId:guid}/imports")]
    public async Task<ActionResult<IReadOnlyList<ImportBatchResponse>>> GetImportBatches(
        Guid walletId,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null) return Unauthorized();
        try
        {
            return Ok(await blockExplorerImportControl.GetImportBatchesAsync(userId.Value, walletId, cancellationToken));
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