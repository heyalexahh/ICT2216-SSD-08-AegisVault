using AegisVault.Api.Domain.Controls;
using Microsoft.AspNetCore.Mvc;

namespace AegisVault.Api.Controllers;

[ApiController]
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
        try
        {
            return Ok(await walletControl.CreateWalletProfileAsync(request, cancellationToken));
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
        [FromQuery] Guid userId,
        [FromQuery] bool includeInactive,
        CancellationToken cancellationToken)
    {
        return Ok(await walletControl.GetWalletProfilesAsync(userId, includeInactive, cancellationToken));
    }

    [HttpGet("/api/wallets/{walletId:guid}")]
    public async Task<ActionResult<WalletProfileResponse>> GetWalletProfile(
        Guid walletId,
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await walletControl.GetWalletProfileAsync(walletId, cancellationToken));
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
        try
        {
            return Ok(await walletControl.EditWalletProfileAsync(walletId, request, cancellationToken));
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
        try
        {
            return Ok(await walletControl.DeactivateWalletProfileAsync(walletId, cancellationToken));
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
        try
        {
            return Ok(await walletVerificationControl.CreateChallengeAsync(walletId, cancellationToken));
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
        try
        {
            return Ok(await walletVerificationControl.VerifyChallengeAsync(walletId, request, cancellationToken));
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
        try
        {
            return Ok(await blockExplorerImportControl.CreateImportBatchAsync(walletId, request, cancellationToken));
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
        try
        {
            return Ok(await blockExplorerImportControl.GetImportBatchesAsync(walletId, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { error = ex.Message });
        }
    }
}