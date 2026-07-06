using System.Text.Json;

namespace AegisVault.Api.Middleware;

// FSR-3.2/3.4/3.5, GSR-2.1: fail secure. Any unhandled exception is logged server-side with
// context and the client gets a generic message + correlation id, never a stack trace or path.
public sealed class GlobalExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionMiddleware> _logger;

    public GlobalExceptionMiddleware(RequestDelegate next, ILogger<GlobalExceptionMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            var correlationId = context.TraceIdentifier;
            _logger.LogError(ex, "Unhandled exception on {Method} {Path} (correlation {CorrelationId}).",
                context.Request.Method, context.Request.Path, correlationId);

            if (context.Response.HasStarted)
            {
                throw;
            }

            context.Response.Clear();
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            context.Response.ContentType = "application/json";
            context.Response.Headers["X-Correlation-Id"] = correlationId;
            var body = JsonSerializer.Serialize(new
            {
                error = "An unexpected error occurred.",
                correlationId,
            });
            await context.Response.WriteAsync(body);
        }
    }
}
