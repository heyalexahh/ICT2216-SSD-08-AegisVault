using System.Security.Cryptography;

namespace AegisVault.Api.Middleware;

// FSR-2.3: double-submit CSRF token on top of the SameSite=Strict session cookie.
// The aegis_csrf cookie is HttpOnly (so JS/XSS can't read or exfiltrate it); the current token is
// handed to the SPA in the X-CSRF-Token response header instead, and the SPA echoes it back in the
// X-CSRF-Token request header on unsafe methods. Pre-session auth bootstrap routes are exempt.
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
        var path = context.Request.Path.Value ?? "";
        var isApi = path.StartsWith("/api/", StringComparison.OrdinalIgnoreCase);

        // Ensure the caller has a token, and hand the current value back in the response header on
        // every /api response so the SPA can read it (the cookie itself is HttpOnly and unreadable
        // to JS). Issued pre-login too, so a token is always available before the first unsafe call.
        if (isApi)
        {
            var token = context.Request.Cookies[CookieName];
            if (string.IsNullOrEmpty(token))
            {
                token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
                context.Response.Cookies.Append(CookieName, token, new CookieOptions
                {
                    HttpOnly = true, // the token reaches the SPA via the response header, not document.cookie
                    Secure = context.Request.IsHttps,
                    SameSite = SameSiteMode.Strict,
                    Path = "/",
                });
            }
            context.Response.Headers[HeaderName] = token;
        }

        var hasSession = context.Request.Cookies.ContainsKey(SessionCookie);
        var method = context.Request.Method;
        var isUnsafe = HttpMethods.IsPost(method) || HttpMethods.IsPut(method)
            || HttpMethods.IsPatch(method) || HttpMethods.IsDelete(method);

        if (hasSession && isUnsafe && isApi && !ExemptPaths.Contains(path))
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

        await _next(context);
    }
}
