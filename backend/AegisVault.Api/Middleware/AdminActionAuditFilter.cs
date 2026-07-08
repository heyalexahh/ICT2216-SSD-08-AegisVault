using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using AegisVault.Api.Domain.Controls;
using AegisVault.Api.Domain.Entities.Audit;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;

namespace AegisVault.Api.Middleware;

// Function 7 (audit) hook over Function 6 (admin) mutations. Every state-changing
// admin request is audited automatically after it succeeds, so a new admin endpoint
// can't silently go unlogged just because someone forgot to add an emit call.
public sealed class AdminActionAuditFilter : IAsyncActionFilter
{
    // the admin-supplied reason lands in the immutable chain, so cap it before it's hashed in
    public const int MaxReasonLength = 500;

    // known actions get a specific event type; anything else falls back to ADMIN_ACTION.
    // public so the audit reader's allowlist can be cross-checked against it (see tests).
    public static readonly IReadOnlyDictionary<string, (AuditEventType Type, string Summary)> Mapped =
        new Dictionary<string, (AuditEventType, string)>(StringComparer.OrdinalIgnoreCase)
        {
            ["Disable"] = (AuditEventType.ADMIN_ACCOUNT_DISABLED, "Administrator disabled a user account and revoked its sessions."),
            ["Enable"] = (AuditEventType.ADMIN_ACCOUNT_ENABLED, "Administrator re-enabled a user account."),
            ["Unlock"] = (AuditEventType.ADMIN_ACCOUNT_UNLOCKED, "Administrator unlocked a user account."),
            ["ForcePasswordReset"] = (AuditEventType.ADMIN_PASSWORD_RESET_FORCED, "Administrator forced a password reset on a user account."),
        };

    private readonly AuditLogControl _auditLog;

    public AdminActionAuditFilter(AuditLogControl auditLog)
    {
        _auditLog = auditLog;
    }

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var executed = await next();

        // reads aren't state changes; only audit mutations that actually succeeded
        if (HttpMethods.IsGet(context.HttpContext.Request.Method))
        {
            return;
        }

        if (executed.Exception is not null && !executed.ExceptionHandled)
        {
            return;
        }

        var status = (executed.Result as IStatusCodeActionResult)?.StatusCode ?? StatusCodes.Status200OK;
        if (status is < 200 or >= 300)
        {
            return;
        }

        var actionName = (context.ActionDescriptor as ControllerActionDescriptor)?.ActionName ?? "Unknown";
        var (eventType, baseSummary) = ResolveEvent(actionName);

        // grab the admin-supplied reason from the request DTO so accountability isn't limited
        // to the hardcoded summary. Old entries (and reason-less actions) stay summary-only.
        var reason = ExtractReason(context.ActionArguments.Values);
        var summary = ComposeSummary(baseSummary, reason);

        Guid? targetId = context.RouteData.Values.TryGetValue("userId", out var raw)
            && Guid.TryParse(raw?.ToString(), out var parsed)
            ? parsed
            : null;

        await _auditLog.AppendSafeAsync(
            eventType,
            AuditSeverity.MEDIUM,
            summary,
            GetActorId(context.HttpContext.User),
            "ADMINISTRATOR",
            AuditTargetType.USER_ACCOUNT,
            targetId,
            null,
            context.HttpContext.RequestAborted);
    }

    // maps the MVC action name to its audit event type + base summary
    public static (AuditEventType Type, string Summary) ResolveEvent(string actionName) =>
        Mapped.TryGetValue(actionName, out var mapped)
            ? mapped
            : (AuditEventType.ADMIN_ACTION, $"Administrator performed action '{actionName}'.");

    // finds a non-empty Reason property on any bound argument (the request DTO). Reflection keeps
    // the filter decoupled from the concrete DTO type; each mutating action just needs a Reason.
    public static string? ExtractReason(IEnumerable<object?> arguments) =>
        arguments
            .Select(arg => arg?.GetType().GetProperty("Reason")?.GetValue(arg) as string)
            .FirstOrDefault(reason => !string.IsNullOrWhiteSpace(reason));

    // appends the trimmed, length-capped reason to the base summary; no reason keeps it unchanged
    public static string ComposeSummary(string baseSummary, string? reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            return baseSummary;
        }

        var trimmed = reason.Trim();
        if (trimmed.Length > MaxReasonLength)
        {
            trimmed = trimmed[..MaxReasonLength];
        }

        return $"{baseSummary} Reason: {trimmed}";
    }

    private static Guid GetActorId(ClaimsPrincipal user)
    {
        var claim = user.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? user.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        return Guid.TryParse(claim, out var id) ? id : Guid.Empty;
    }
}
