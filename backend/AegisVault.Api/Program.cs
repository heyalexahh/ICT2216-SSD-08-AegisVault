using AegisVault.Api.Data.UnitOfWork;
using AegisVault.Api.Data.Interfaces.Audit;
using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Data.Mappers.Audit;
using AegisVault.Api.Data.Mappers.App;
using AegisVault.Api.Domain.Controls;
using AegisVault.Api.Domain.Entities.Audit;
using AegisVault.Api.Domain.Entities.App;
using AegisVault.Api.Domain.Interfaces;
using AegisVault.Api.Domain.Services;
using AegisVault.Api.Services.App;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);
var appDbDataSourceBuilder = new NpgsqlDataSourceBuilder(builder.Configuration.GetConnectionString("AppDb"));
appDbDataSourceBuilder.MapEnum<UserRole>("users.user_role");
appDbDataSourceBuilder.MapEnum<AccountStatus>("users.account_status");
appDbDataSourceBuilder.MapEnum<ClientType>("users.client_type");
appDbDataSourceBuilder.MapEnum<RecoveryCodeType>("users.recovery_code_type");
appDbDataSourceBuilder.MapEnum<ReauthPurpose>("users.reauth_purpose");
appDbDataSourceBuilder.MapEnum<SeverityLevel>("users.severity_level");
appDbDataSourceBuilder.MapEnum<ChallengeStatus>("users.challenge_status");
appDbDataSourceBuilder.MapEnum<NotificationEventType>("users.notification_event_type");
appDbDataSourceBuilder.MapEnum<NotificationChannel>("users.notification_channel");
appDbDataSourceBuilder.MapEnum<DeliveryStatus>("users.delivery_status");
appDbDataSourceBuilder.MapEnum<ScopeType>("users.scope_type");
appDbDataSourceBuilder.MapEnum<ActionType>("users.action_type");
appDbDataSourceBuilder.MapEnum<RiskParameterDataType>("users.risk_parameter_data_type");
appDbDataSourceBuilder.MapEnum<NetworkType>("users.network_type");
appDbDataSourceBuilder.MapEnum<RecipientStatus>("users.recipient_status");
appDbDataSourceBuilder.MapEnum<WalletOwnershipStatus>("users.wallet_ownership_status");
appDbDataSourceBuilder.MapEnum<ImportStatus>("users.import_status");
appDbDataSourceBuilder.MapEnum<TransactionSourceType>("users.transaction_source_type");
appDbDataSourceBuilder.MapEnum<TransactionStatus>("users.transaction_status");
appDbDataSourceBuilder.MapEnum<RiskLevel>("users.risk_level");
appDbDataSourceBuilder.MapEnum<ApprovalStatus>("users.approval_status");
var appDbDataSource = appDbDataSourceBuilder.Build();

var auditDbDataSourceBuilder = new NpgsqlDataSourceBuilder(builder.Configuration.GetConnectionString("AuditDb"));
auditDbDataSourceBuilder.EnableUnmappedTypes();
auditDbDataSourceBuilder.MapEnum<AuditEventType>("audit.event_type");
auditDbDataSourceBuilder.MapEnum<AuditSeverity>("audit.severity");
auditDbDataSourceBuilder.MapEnum<AuditTargetType>("audit.target_type");
auditDbDataSourceBuilder.MapEnum<AuditExportFormat>("audit.export_format");
auditDbDataSourceBuilder.MapEnum<AuditExportStatus>("audit.export_status");
auditDbDataSourceBuilder.MapEnum<AuditVerificationResult>("audit.verification_result");
var auditDbDataSource = auditDbDataSourceBuilder.Build();

// SFR-7.7: separate SELECT-only connection for auditor reads. Falls back to the writer
// connection when AuditReaderDb isn't configured (unit tests / bare dotnet run).
var auditReaderConn = builder.Configuration.GetConnectionString("AuditReaderDb")
    ?? builder.Configuration.GetConnectionString("AuditDb");
var auditReaderDataSourceBuilder = new NpgsqlDataSourceBuilder(auditReaderConn);
auditReaderDataSourceBuilder.EnableUnmappedTypes();
auditReaderDataSourceBuilder.MapEnum<AuditEventType>("audit.event_type");
auditReaderDataSourceBuilder.MapEnum<AuditSeverity>("audit.severity");
auditReaderDataSourceBuilder.MapEnum<AuditTargetType>("audit.target_type");
auditReaderDataSourceBuilder.MapEnum<AuditExportFormat>("audit.export_format");
auditReaderDataSourceBuilder.MapEnum<AuditExportStatus>("audit.export_status");
auditReaderDataSourceBuilder.MapEnum<AuditVerificationResult>("audit.verification_result");
var auditReaderDataSource = auditReaderDataSourceBuilder.Build();

builder.Services.AddDbContext<AuditReaderDbContext>(options =>
    options.UseNpgsql(auditReaderDataSource, npgsqlOptions =>
    {
        npgsqlOptions.MapEnum<AuditEventType>("event_type", "audit");
        npgsqlOptions.MapEnum<AuditSeverity>("severity", "audit");
        npgsqlOptions.MapEnum<AuditTargetType>("target_type", "audit");
        npgsqlOptions.MapEnum<AuditExportFormat>("export_format", "audit");
        npgsqlOptions.MapEnum<AuditExportStatus>("export_status", "audit");
        npgsqlOptions.MapEnum<AuditVerificationResult>("verification_result", "audit");
    }));
    
// EF's MapEnum wants the schema as a separate arg here. dotted names like
// "audit.event_type" break the generated SQL casts with 42704 "type does not exist"
builder.Services.AddDbContext<AuditDbContext>(options =>
    options.UseNpgsql(auditDbDataSource, npgsqlOptions =>
    {
        npgsqlOptions.MapEnum<AuditEventType>("event_type", "audit");
        npgsqlOptions.MapEnum<AuditSeverity>("severity", "audit");
        npgsqlOptions.MapEnum<AuditTargetType>("target_type", "audit");
        npgsqlOptions.MapEnum<AuditExportFormat>("export_format", "audit");
        npgsqlOptions.MapEnum<AuditExportStatus>("export_status", "audit");
        npgsqlOptions.MapEnum<AuditVerificationResult>("verification_result", "audit");
    }));

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(appDbDataSource, npgsqlOptions =>
    {
        npgsqlOptions.MapEnum<UserRole>("user_role", "users");
        npgsqlOptions.MapEnum<AccountStatus>("account_status", "users");
        npgsqlOptions.MapEnum<ClientType>("client_type", "users");
        npgsqlOptions.MapEnum<RecoveryCodeType>("recovery_code_type", "users");
        npgsqlOptions.MapEnum<ReauthPurpose>("reauth_purpose", "users");
        npgsqlOptions.MapEnum<SeverityLevel>("severity_level", "users");
        npgsqlOptions.MapEnum<ChallengeStatus>("challenge_status", "users");
        npgsqlOptions.MapEnum<NotificationEventType>("notification_event_type", "users");
        npgsqlOptions.MapEnum<NotificationChannel>("notification_channel", "users");
        npgsqlOptions.MapEnum<DeliveryStatus>("delivery_status", "users");
        npgsqlOptions.MapEnum<ScopeType>("scope_type", "users");
        npgsqlOptions.MapEnum<ActionType>("action_type", "users");
        npgsqlOptions.MapEnum<RiskParameterDataType>("risk_parameter_data_type", "users");
        npgsqlOptions.MapEnum<NetworkType>("network_type", "users");
        npgsqlOptions.MapEnum<RecipientStatus>("recipient_status", "users");
        npgsqlOptions.MapEnum<WalletOwnershipStatus>("wallet_ownership_status", "users");
        npgsqlOptions.MapEnum<ImportStatus>("import_status", "users");
        npgsqlOptions.MapEnum<TransactionSourceType>("transaction_source_type", "users");
        npgsqlOptions.MapEnum<TransactionStatus>("transaction_status", "users");
        npgsqlOptions.MapEnum<RiskLevel>("risk_level", "users");
        npgsqlOptions.MapEnum<ApprovalStatus>("approval_status", "users");
    }));

// data-protection keys encrypt the TOTP secrets, so persist them to the docker volume,
// otherwise a container rebuild makes every stored secret undecryptable
builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo("/var/aegis/dp-keys"))
    .SetApplicationName("AegisVault");

// FSR-6.2: lets AuditLogControl stamp source IP / user agent on every audit entry
builder.Services.AddHttpContextAccessor();
// AES-256-GCM at rest for TOTP secrets and the audit signing key (FSR-1.3, NFSR-5.2)
builder.Services.AddSingleton<iSecretProtector, AesGcmSecretProtector>();
// FSR-4.2: scheduled expired-session cleanup
builder.Services.AddHostedService<SessionCleanupService>();
// FSR-6.5 / NFSR-6.1: periodic proof-of-work anchoring of the audit chain
builder.Services.AddHostedService<AuditAnchoringService>();

// risk-parameter services
builder.Services.AddScoped<SystemRiskParametersControl>();
builder.Services.AddScoped<UserRiskThresholdsControl>();
builder.Services.AddScoped<iSystemRiskParametersReadMapper, SystemRiskParametersMapper>();
builder.Services.AddScoped<iSystemRiskParametersWriteMapper, SystemRiskParametersMapper>();
builder.Services.AddScoped<iUserRiskThresholdReadMapper, UserRiskThresholdMapper>();
builder.Services.AddScoped<iUserRiskThresholdWriteMapper, UserRiskThresholdMapper>();

// transactions + risk evaluation + approvals
builder.Services.AddScoped<TransactionControl>();
builder.Services.AddScoped<TransactionApprovalsControl>();
builder.Services.AddScoped<RiskEvaluationControl>();
builder.Services.AddScoped<iTransactionRecordMapper, TransactionRecordMapper>();
builder.Services.AddScoped<iRiskEvaluationReadMapper, RiskEvaluationMapper>();
builder.Services.AddScoped<iRiskEvaluationWriteMapper, RiskEvaluationMapper>();
builder.Services.AddScoped<iTransactionApprovalMapper, TransactionApprovalMapper>();

// audit + notification mappers
builder.Services.AddScoped<iAuditLogMapper, AuditLogMapper>();
builder.Services.AddScoped<iAuditAnchorMapper, AuditAnchorMapper>();
builder.Services.AddScoped<iAuditExportMapper, AuditExportMapper>();
builder.Services.AddScoped<iAuditVerificationMapper, AuditVerificationMapper>();
builder.Services.AddScoped<iNotificationMapper, NotificationMapper>();

// FR-7.1/7.3/7.4: audit stack, signed hash chain plus verification and exports
builder.Services.AddScoped<iAuditHashingService, AuditHashingService>();
builder.Services.AddScoped<iAuditSigningService, AuditSigningService>();
builder.Services.AddScoped<AuditCanonicalizer>();
builder.Services.AddScoped<AuditLogControl>();
builder.Services.AddScoped<AuditVerificationControl>();
builder.Services.AddScoped<AuditExportControl>();

// FR-5.2/5.3: both interfaces resolve to the same scoped NotificationControl
builder.Services.AddScoped<NotificationControl>();
builder.Services.AddScoped<iNotificationSender>(sp => sp.GetRequiredService<NotificationControl>());
builder.Services.AddScoped<iNotification>(sp => sp.GetRequiredService<NotificationControl>());

// Function 3 - Wallet & Trusted Recipient management (UC-04, UC-05).
builder.Services.AddScoped<iWalletProfileMapper, WalletProfileMapper>();
builder.Services.AddScoped<iTrustedRecipientMapper, TrustedRecipientMapper>();
builder.Services.AddScoped<iWalletVerificationMapper, WalletVerificationMapper>();
builder.Services.AddScoped<iBlockExplorerImportMapper, BlockExplorerImportMapper>();
builder.Services.AddScoped<WalletControl>();
builder.Services.AddScoped<WalletVerificationControl>();
builder.Services.AddScoped<TrustedRecipientsControl>();
builder.Services.AddScoped<BlockExplorerImportControl>();
builder.Services.AddHttpClient();

// SFR-1.3: Have I Been Pwned breach-password check. Typed client with a short timeout and
// the API-required User-Agent; base address is the Pwned Passwords range endpoint.
builder.Services.AddHttpClient<iPwnedPasswordClient, HibpPwnedPasswordClient>(client =>
{
    client.BaseAddress = new Uri("https://api.pwnedpasswords.com/");
    client.Timeout = TimeSpan.FromSeconds(3);
    client.DefaultRequestHeaders.UserAgent.ParseAdd("AegisVault-PwnedPasswordCheck");
});

// Auth Controls.
builder.Services.AddScoped<AdminAlertControl>();
builder.Services.AddScoped<AuthenticationControl>();
builder.Services.AddScoped<AccountRecoveryControl>();
builder.Services.AddScoped<UserAccountControl>();
builder.Services.AddScoped<UserSessionControl>();
builder.Services.AddScoped<ReauthenticationControl>();
builder.Services.AddScoped<iReauthentication, AuthenticatorAdapter>();

// Admin account management (FR-6.1 / FR-6.2).
builder.Services.AddScoped<AdminUserManagementControl>();
// audits every mutating admin request automatically (FR-6.2)
builder.Services.AddScoped<AegisVault.Api.Middleware.AdminActionAuditFilter>();

// Auth Mappers.
builder.Services.AddScoped<iUserAccountMapper, UserAccountMapper>();
builder.Services.AddScoped<iUserCredentialMapper, UserCredentialMapper>();
builder.Services.AddScoped<iSessionMapper, SessionMapper>();
builder.Services.AddScoped<iAccountRecoveryMapper, AccountRecoveryMapper>();
builder.Services.AddScoped<iReauthenticationChallengesMapper, ReauthenticationChallengesMapper>();
builder.Services.AddScoped<iRateLimitCountersMapper, RateLimitCountersMapper>();

// outbound email goes through SmtpEmailClient (gmail smtp), swap here to change provider
builder.Services.AddScoped<iNotificationEmailClient, SmtpEmailClient>();

// JWT bearer, but the token comes from the httpOnly cookie instead of the Authorization header.
// the jti session lookup in OnTokenValidated is what makes logout actually work
var jwtCfg = builder.Configuration.GetSection("Jwt");
var jwtSigningKey = jwtCfg["SigningKey"];
if (string.IsNullOrWhiteSpace(jwtSigningKey))
{
    // nothing committed to source. in Development we mint a throwaway key so `dotnet run` works out
    // of the box (tokens just don't survive a restart). anywhere else a real key is required - we'd
    // rather fail startup than run on a missing or guessable secret.
    if (builder.Environment.IsDevelopment())
    {
        jwtSigningKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        builder.Configuration["Jwt:SigningKey"] = jwtSigningKey;
    }
    else
    {
        throw new InvalidOperationException("Jwt:SigningKey is not configured.");
    }
}
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtCfg["Issuer"],
            ValidAudience = jwtCfg["Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSigningKey)),
            NameClaimType = ClaimTypes.NameIdentifier,
            RoleClaimType = ClaimTypes.Role,
        };
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = ctx =>
            {
                if (ctx.Request.Cookies.TryGetValue("aegis_session", out var token) && !string.IsNullOrEmpty(token))
                {
                    ctx.Token = token;
                }
                return Task.CompletedTask;
            },
            OnTokenValidated = async ctx =>
            {
                // pending tokens only work for /verify-totp, reject them everywhere else
                // so the TOTP step can't be skipped
                var stage = ctx.Principal?.FindFirst("stage")?.Value;
                if (stage == "pending")
                {
                    ctx.Fail("Pending-auth tokens cannot authorize protected routes.");
                    return;
                }
                var jti = ctx.Principal?.FindFirst(JwtRegisteredClaimNames.Jti)?.Value;
                if (string.IsNullOrEmpty(jti))
                {
                    ctx.Fail("Missing jti claim.");
                    return;
                }
                var mapper = ctx.HttpContext.RequestServices.GetRequiredService<iSessionMapper>();
                var session = await mapper.FindByJwtIdAsync(jti);
                var now = DateTimeOffset.UtcNow;
                // NFSR-3.1: reject on revoke, idle timeout, or the 12h absolute cap
                var cfg = ctx.HttpContext.RequestServices.GetRequiredService<IConfiguration>();
                var absoluteHours = int.TryParse(cfg["Security:Session:AbsoluteHours"], out var h) && h > 0 ? h : 12;
                var idleMinutes = int.TryParse(cfg["Security:Session:IdleMinutes"], out var m) && m > 0 ? m : 15;
                if (session is null
                    || session.RevokedAt is not null
                    || session.ExpiresAt < now
                    || session.IssuedAt.AddHours(absoluteHours) < now)
                {
                    ctx.Fail("Session revoked or expired.");
                    return;
                }
                // slide the idle deadline forward, capped at the absolute deadline
                var slid = now.AddMinutes(idleMinutes);
                var absolute = session.IssuedAt.AddHours(absoluteHours);
                await mapper.TouchAsync(jti, slid < absolute ? slid : absolute);
            },
            // a signed-in caller hitting a route their role can't reach (say a USER poking /api/admin/*)
            // used to leave no trace. record it so the auditor can see privilege probing. AppendSafeAsync
            // swallows its own errors, so this never throws back into the request.
            OnForbidden = async ctx =>
            {
                var auditLog = ctx.HttpContext.RequestServices.GetService<AuditLogControl>();
                var sub = ctx.Principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value
                    ?? ctx.Principal?.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
                if (auditLog is not null && Guid.TryParse(sub, out var actorId))
                {
                    var role = ctx.Principal?.FindFirst(ClaimTypes.Role)?.Value ?? "USER";
                    await auditLog.AppendSafeAsync(
                        AuditEventType.ACCESS_DENIED,
                        AuditSeverity.MEDIUM,
                        $"Access denied to {ctx.HttpContext.Request.Method} {ctx.HttpContext.Request.Path}.",
                        actorId,
                        role,
                        AuditTargetType.USER_ACCOUNT,
                        actorId,
                        null,
                        ctx.HttpContext.RequestAborted);
                    var adminAlert = ctx.HttpContext.RequestServices.GetService<AdminAlertControl>();
                    if (adminAlert is not null)
                    {
                        await adminAlert.RaiseAsync(
                            NotificationEventType.SECURITY_ALERT,
                            "Privilege escalation attempt",
                            $"A signed-in {role} was denied access to {ctx.HttpContext.Request.Method} {ctx.HttpContext.Request.Path}.",
                            ctx.HttpContext.RequestAborted);
                    }
                }
            }
        };
    });
builder.Services.AddAuthorization();

// nginx terminates TLS and proxies plain HTTP to us, so trust X-Forwarded-Proto/-For (it always
// sets them). without this Request.IsHttps is always false, which quietly drops the Secure cookie
// flag and HSTS, and lumps every client's login rate limit onto the proxy's one IP. in prod only
// nginx binds host ports (the backend binds none), so trusting the single hop is safe.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.ForwardLimit = 1;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

// CORS for the SPA dev origin (prod origins come in via env)
var allowedOrigins = (builder.Configuration["Cors:AllowedOrigins"] ?? "")
    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
builder.Services.AddCors(o => o.AddPolicy("spa", p => p
    .WithOrigins(allowedOrigins)
    .AllowAnyHeader()
    .AllowAnyMethod()
    // expose the CSRF token header so a cross-origin SPA can read it (same-origin needs no exposure)
    .WithExposedHeaders("X-CSRF-Token")
    .AllowCredentials()));

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

var app = builder.Build();

// Must run before anything reads Request.IsHttps / RemoteIpAddress (security headers,
// cookie Secure flag, rate limiting) so they see the real client scheme and IP.
app.UseForwardedHeaders();

// FSR-3.2/3.4/3.5, GSR-2.1: catch-all so unhandled errors log server-side and return generic JSON
app.UseMiddleware<AegisVault.Api.Middleware.GlobalExceptionMiddleware>();

// FSR-1.5: security headers as defence-in-depth (nginx sets them at the edge in production too)
app.Use(async (context, next) =>
{
    var headers = context.Response.Headers;
    headers["X-Content-Type-Options"] = "nosniff";
    headers["X-Frame-Options"] = "DENY";
    headers["Referrer-Policy"] = "no-referrer";
    headers["Permissions-Policy"] = "geolocation=(), microphone=(), camera=()";
    // HSTS is left to nginx at the edge. we used to set it here as well, but behind the proxy
    // that meant two Strict-Transport-Security headers on the same response, which the spec
    // says a browser should reject all but the first of - so one source only.
    await next();
});

app.UseCors("spa");
// FSR-2.3: double-submit CSRF check, after CORS so preflight still works
app.UseMiddleware<AegisVault.Api.Middleware.CsrfMiddleware>();
app.UseAuthentication();
app.UseAuthorization();

// just opens a connection and runs SELECT 1 to prove the DB is reachable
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

// health check for both DBs, conn strings come from the compose env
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

app.MapControllers();

app.Run();