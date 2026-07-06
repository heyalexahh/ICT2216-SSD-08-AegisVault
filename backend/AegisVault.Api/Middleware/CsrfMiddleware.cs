using System.Security.Cryptography;

namespace AegisVault.Api.Middleware;

// FSR-2.3: double-submit CSRF token on top of the SameSite=Strict session cookie.
// A readable aegis_csrf cookie is issued alongside a session; unsafe methods on cookie-authenticated
// API calls must echo it in the X-CSRF-Token header. Pre-session auth bootstrap routes are exempt.
public sealed class CsrfMiddleware
{
    private const string CookieName = "aegis_csrf";
    private const string HeaderName = "X-CSRF-Token";
    private const string SessionCookie = "aegis_session";

    private static readonly HashSet<string> ExemptPaths = new(StringComparer.OrdinalIgnoreCase)
    {
        "/api/WebPortal/login",
        "/api/WebPortal/register",
        "/api/WebPortal/verify-totp",
        "/api/WebPortal/logout",
        "/api/WebPortal/forgot-password",
        "/api/WebPortal/verify-reset-code",
        "/api/WebPortal/reset-password",
    };

    private readonly RequestDelegate _next;

    public CsrfMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var hasSession = context.Request.Cookies.ContainsKey(SessionCookie);
        var method = context.Request.Method;
        var isUnsafe = HttpMethods.IsPost(method) || HttpMethods.IsPut(method)
            || HttpMethods.IsPatch(method) || HttpMethods.IsDelete(method);
        var path = context.Request.Path.Value ?? "";

        if (hasSession && isUnsafe && path.StartsWith("/api/", StringComparison.OrdinalIgnoreCase)
            && !ExemptPaths.Contains(path))
        {
            var cookieToken = context.Request.Cookies[CookieName];
            var headerToken = context.Request.Headers[HeaderName].ToString();
            if (string.IsNullOrEmpty(cookieToken) || string.IsNullOrEmpty(headerToken)
                || !CryptographicOperations.FixedTimeEquals(
                    System.Text.Encoding.UTF8.GetBytes(cookieToken),
                    System.Text.Encoding.UTF8.GetBytes(headerToken)))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                context.Response.ContentType = "application/json";
                await context.Response.WriteAsync("{\"error\":\"CSRF token missing or invalid.\"}");
                return;
            }
        }

        // issue the token cookie on any /api request that lacks one, so the SPA always holds a
        // token before it makes an unsafe call (issued pre-login too; the token isn't a secret,
        // it just has to be unreadable cross-site, which same-origin + SameSite give)
        if (path.StartsWith("/api/", StringComparison.OrdinalIgnoreCase) && !context.Request.Cookies.ContainsKey(CookieName))
        {
            var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
            context.Response.Cookies.Append(CookieName, token, new CookieOptions
            {
                HttpOnly = false, // the SPA must read it to echo in the header
                Secure = context.Request.IsHttps,
                SameSite = SameSiteMode.Strict,
                Path = "/",
            });
        }

        await _next(context);
    }
}
