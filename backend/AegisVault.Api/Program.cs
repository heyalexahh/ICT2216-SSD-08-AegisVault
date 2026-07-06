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
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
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

// EF-level MapEnum takes the schema as a separate argument. Embedding it in the name
// ("audit.event_type") makes EF quote the whole string as a single identifier when it
// emits SQL casts for inline enum constants, which fails with 42704 "type does not exist".
// (The NpgsqlDataSourceBuilder.MapEnum calls above are core Npgsql, where dotted names are correct.)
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

// Data Protection is required by AuthenticationControl to encrypt TOTP secrets.
// Keys must survive container rebuilds — otherwise old TOTP secrets become undecryptable.
// The path is mounted from a named docker volume; SetApplicationName pins the key ring so
// two apps sharing the folder don't collide.
builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo("/var/aegis/dp-keys"))
    .SetApplicationName("AegisVault");

// Risk-parameter services (existing).
builder.Services.AddScoped<SystemRiskParametersControl>();
builder.Services.AddScoped<UserRiskThresholdsControl>();
builder.Services.AddScoped<iSystemRiskParametersReadMapper, SystemRiskParametersMapper>();
builder.Services.AddScoped<iSystemRiskParametersWriteMapper, SystemRiskParametersMapper>();
builder.Services.AddScoped<iUserRiskThresholdReadMapper, UserRiskThresholdMapper>();
builder.Services.AddScoped<iUserRiskThresholdWriteMapper, UserRiskThresholdMapper>();

// Transaction submission, risk evaluation, and approval services.
builder.Services.AddScoped<TransactionControl>();
builder.Services.AddScoped<TransactionApprovalsControl>();
builder.Services.AddScoped<RiskEvaluationControl>();
builder.Services.AddScoped<ITransactionRecordMapper, TransactionRecordMapper>();
builder.Services.AddScoped<iRiskEvaluationReadMapper, RiskEvaluationMapper>();
builder.Services.AddScoped<iRiskEvaluationWriteMapper, RiskEvaluationMapper>();
builder.Services.AddScoped<ITransactionApprovalMapper, TransactionApprovalMapper>();

// Audit and notification services.
builder.Services.AddScoped<IAuditLogMapper, AuditLogMapper>();
builder.Services.AddScoped<IAuditAnchorMapper, AuditAnchorMapper>();
builder.Services.AddScoped<IAuditExportMapper, AuditExportMapper>();
builder.Services.AddScoped<IAuditVerificationMapper, AuditVerificationMapper>();
builder.Services.AddScoped<IAuditHashingService, AuditHashingService>();
builder.Services.AddScoped<IAuditSigningService, AuditSigningService>();
builder.Services.AddScoped<AuditCanonicalizer>();
builder.Services.AddScoped<AuditLogControl>();
builder.Services.AddScoped<AuditVerificationControl>();
builder.Services.AddScoped<AuditExportControl>();
builder.Services.AddScoped<INotificationMapper, NotificationMapper>();
builder.Services.AddScoped<INotificationSender, NotificationControl>();

// Function 3 - Wallet & Trusted Recipient management (UC-04, UC-05).
builder.Services.AddScoped<IWalletProfileMapper, WalletProfileMapper>();
builder.Services.AddScoped<ITrustedRecipientMapper, TrustedRecipientMapper>();
builder.Services.AddScoped<IWalletVerificationMapper, WalletVerificationMapper>();
builder.Services.AddScoped<IBlockExplorerImportMapper, BlockExplorerImportMapper>();
builder.Services.AddScoped<WalletControl>();
builder.Services.AddScoped<WalletVerificationControl>();
builder.Services.AddScoped<TrustedRecipientsControl>();
builder.Services.AddScoped<BlockExplorerImportControl>();
builder.Services.AddHttpClient();
// Auth Controls.
builder.Services.AddScoped<AuthenticationControl>();
builder.Services.AddScoped<AccountRecoveryControl>();
builder.Services.AddScoped<UserAccountControl>();
builder.Services.AddScoped<UserSessionControl>();
builder.Services.AddScoped<ReauthenticationControl>();
builder.Services.AddScoped<iReauthentication, AuthenticatorAdapter>();

// Admin account management (FR-6.1 / FR-6.2).
builder.Services.AddScoped<AdminUserManagementControl>();

// Auth Mappers.
builder.Services.AddScoped<IUserAccountMapper, UserAccountMapper>();
builder.Services.AddScoped<IUserCredentialMapper, UserCredentialMapper>();
builder.Services.AddScoped<ISessionMapper, SessionMapper>();
builder.Services.AddScoped<IAccountRecoveryMapper, AccountRecoveryMapper>();
builder.Services.AddScoped<IReauthenticationChallengesMapper, ReauthenticationChallengesMapper>();
builder.Services.AddScoped<IRateLimitCountersMapper, RateLimitCountersMapper>();

// Outbound email seam. AccountRecoveryControl (and future notification flows for FR-5.3)
// depend on INotificationEmailClient; SesEmailClient is the AWS SES implementation. Swap the
// concrete type here to move to a different provider without touching callers.
builder.Services.AddScoped<INotificationEmailClient, SesEmailClient>();

// JWT bearer scheme, but reading the token from an httpOnly cookie instead of the Authorization header.
// A DB session-row lookup on jti in OnTokenValidated is what makes logout actually invalidate the token.
var jwtCfg = builder.Configuration.GetSection("Jwt");
var jwtSigningKey = jwtCfg["SigningKey"]
    ?? throw new InvalidOperationException("Jwt:SigningKey is not configured.");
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
                // Pending-auth JWTs are strictly for the /verify-totp handshake — reject them
                // anywhere the middleware runs to prevent bypass of the TOTP step.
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
                var mapper = ctx.HttpContext.RequestServices.GetRequiredService<ISessionMapper>();
                var session = await mapper.FindByJwtIdAsync(jti);
                if (session is null || session.RevokedAt is not null || session.ExpiresAt < DateTimeOffset.UtcNow)
                {
                    ctx.Fail("Session revoked or expired.");
                }
            }
        };
    });
builder.Services.AddAuthorization();

// CORS for the SPA dev origin (and any prod origins passed via env).
var allowedOrigins = (builder.Configuration["Cors:AllowedOrigins"] ?? "")
    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
builder.Services.AddCors(o => o.AddPolicy("spa", p => p
    .WithOrigins(allowedOrigins)
    .AllowAnyHeader()
    .AllowAnyMethod()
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

app.UseCors("spa");
app.UseAuthentication();
app.UseAuthorization();

// Open a connection and run SELECT 1  Eproves the DB is reachable.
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

app.MapControllers();

app.Run();
