using Npgsql;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

// Open a connection and run SELECT 1 — proves the DB is reachable.
async Task<bool> CanConnect(string? connStr)
{
    if (string.IsNullOrWhiteSpace(connStr)) return false;
    try
    {
        await using var conn = new NpgsqlConnection(connStr);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand("SELECT 1", conn);
        await cmd.ExecuteScalarAsync();
        return true;
    }
    catch { return false; }
}

// Single endpoint that checks BOTH databases. Connection strings come from
// the compose env (ConnectionStrings__AppDb / __AuditDb).
app.MapGet("/api/health", async (IConfiguration cfg) =>
{
    var appOk   = await CanConnect(cfg.GetConnectionString("AppDb"));
    var auditOk = await CanConnect(cfg.GetConnectionString("AuditDb"));
    return Results.Ok(new
    {
        status  = appOk && auditOk ? "healthy" : "degraded",
        appDb   = appOk,
        auditDb = auditOk
    });
});

app.Run();
