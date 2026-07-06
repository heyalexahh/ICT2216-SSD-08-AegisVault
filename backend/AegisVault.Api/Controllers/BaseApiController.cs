using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;

namespace AegisVault.Api.Controllers;

// Shared base for the API controllers. Pulls the caller's user id out of the
// JWT claims in one place instead of every controller repeating the same lookup.
public abstract class BaseApiController : ControllerBase
{
    protected Guid? GetAuthenticatedUserId()
    {
        var claim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        return Guid.TryParse(claim, out var userId) ? userId : null;
    }
}
