using AegisVault.Api.Data.UnitOfWork;
using AegisVault.Api.Data.Interfaces.Audit;
using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Data.Mappers.Audit;
using AegisVault.Api.Data.Mappers.App;
using AegisVault.Api.Domain.Controls;
using AegisVault.Api.Domain.Entities.Audit;
using AegisVault.Api.Domain.Entities.App;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);
#pragma warning disable CS0618
NpgsqlConnection.GlobalTypeMapper.EnableUnmappedTypes();
#pragma warning restore CS0618
var appDbDataSourceBuilder = new NpgsqlDataSourceBuilder(builder.Configuration.GetConnectionString("AppDb"));
appDbDataSourceBuilder.EnableUnmappedTypes();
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

builder.Services.AddDbContext<AuditDbContext>(options =>
    options.UseNpgsql(auditDbDataSource, npgsqlOptions =>
    {
        npgsqlOptions.MapEnum<AuditEventType>("audit.event_type");
        npgsqlOptions.MapEnum<AuditSeverity>("audit.severity");
        npgsqlOptions.MapEnum<AuditTargetType>("audit.target_type");
        npgsqlOptions.MapEnum<AuditExportFormat>("audit.export_format");
        npgsqlOptions.MapEnum<AuditExportStatus>("audit.export_status");
        npgsqlOptions.MapEnum<AuditVerificationResult>("audit.verification_result");
    }));

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(appDbDataSource, npgsqlOptions =>
    {
        npgsqlOptions.MapEnum<UserRole>("users.user_role");
        npgsqlOptions.MapEnum<AccountStatus>("users.account_status");
        npgsqlOptions.MapEnum<ClientType>("users.client_type");
        npgsqlOptions.MapEnum<RecoveryCodeType>("users.recovery_code_type");
        npgsqlOptions.MapEnum<ReauthPurpose>("users.reauth_purpose");
        npgsqlOptions.MapEnum<SeverityLevel>("users.severity_level");
        npgsqlOptions.MapEnum<ChallengeStatus>("users.challenge_status");
        npgsqlOptions.MapEnum<NotificationEventType>("users.notification_event_type");
        npgsqlOptions.MapEnum<NotificationChannel>("users.notification_channel");
        npgsqlOptions.MapEnum<DeliveryStatus>("users.delivery_status");
        npgsqlOptions.MapEnum<ScopeType>("users.scope_type");
        npgsqlOptions.MapEnum<ActionType>("users.action_type");
        npgsqlOptions.MapEnum<RiskParameterDataType>("users.risk_parameter_data_type");
        npgsqlOptions.MapEnum<NetworkType>("users.network_type");
        npgsqlOptions.MapEnum<RecipientStatus>("users.recipient_status");
        npgsqlOptions.MapEnum<WalletOwnershipStatus>("users.wallet_ownership_status");
        npgsqlOptions.MapEnum<ImportStatus>("users.import_status");
        npgsqlOptions.MapEnum<TransactionSourceType>("users.transaction_source_type");
        npgsqlOptions.MapEnum<TransactionStatus>("users.transaction_status");
        npgsqlOptions.MapEnum<RiskLevel>("users.risk_level");
        npgsqlOptions.MapEnum<ApprovalStatus>("users.approval_status");
    }));

builder.Services.AddScoped<UserRiskThresholdsControl>();
builder.Services.AddScoped<IAuditLogMapper, AuditLogMapper>();
builder.Services.AddScoped<IAuditAnchorMapper, AuditAnchorMapper>();
builder.Services.AddScoped<IAuditExportMapper, AuditExportMapper>();
builder.Services.AddScoped<IAuditVerificationMapper, AuditVerificationMapper>();
builder.Services.AddScoped<INotificationMapper, NotificationMapper>();
builder.Services.AddScoped<ISystemRiskParametersMapper, SystemRiskParametersMapper>();
builder.Services.AddScoped<IUserRiskThresholdMapper, UserRiskThresholdMapper>();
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

// Open a connection and run SELECT 1  Eproves the DB is reachable.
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
