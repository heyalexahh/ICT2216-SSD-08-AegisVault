using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Data.UnitOfWork;
using Microsoft.EntityFrameworkCore;

namespace AegisVault.Api.Data.Mappers.App;

public class SystemRiskParametersMapper : iSystemRiskParametersReadMapper, iSystemRiskParametersWriteMapper
{
    private readonly AppDbContext db;

    public SystemRiskParametersMapper(AppDbContext db)
    {
        this.db = db;
    }

    public async Task EnsureDefaultsAsync(IEnumerable<SystemRiskParameterSeed> defaults, Guid? adminUserId, CancellationToken cancellationToken)
    {
        var existingCodes = await db.SystemRiskParameters
            .Select(parameter => parameter.ParameterCode)
            .ToListAsync(cancellationToken);
        var existing = existingCodes.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var now = DateTimeOffset.UtcNow;

        foreach (var definition in defaults)
        {
            if (existing.Contains(definition.ParameterCode))
            {
                continue;
            }

            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO users.system_risk_parameters
                    (parameter_id, parameter_code, parameter_name, default_value, min_value, max_value, data_type, updated_by_admin_id, updated_at)
                VALUES
                    ({Guid.NewGuid()}, {definition.ParameterCode}, {definition.ParameterName}, {definition.DefaultValue}, {definition.MinValue}, {definition.MaxValue}, {definition.DataType.ToString()}::users.risk_parameter_data_type, {adminUserId}, {now})
                ON CONFLICT (parameter_code) DO NOTHING
                """, cancellationToken);
        }
    }

    public async Task<IReadOnlyList<SystemRiskParameterRow>> GetAllAsync(CancellationToken cancellationToken)
    {
        var connection = db.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken);
        }

        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT parameter_id, parameter_code, parameter_name, default_value, min_value, max_value, data_type::text, updated_at
            FROM users.system_risk_parameters
            ORDER BY parameter_code
            """;

        var rows = new List<SystemRiskParameterRow>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            rows.Add(new SystemRiskParameterRow(
                reader.GetGuid(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetString(3),
                reader.IsDBNull(4) ? null : reader.GetString(4),
                reader.IsDBNull(5) ? null : reader.GetString(5),
                reader.GetString(6),
                reader.GetFieldValue<DateTimeOffset>(7)));
        }

        return rows;
    }

    public Task UpdateAsync(SystemRiskParameterRow parameter, string defaultValue, string? minValue, string? maxValue, Guid adminUserId, DateTimeOffset updatedAt, CancellationToken cancellationToken)
    {
        return db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE users.system_risk_parameters
            SET default_value = {defaultValue},
                min_value = {minValue ?? parameter.MinValue},
                max_value = {maxValue ?? parameter.MaxValue},
                updated_by_admin_id = {adminUserId},
                updated_at = {updatedAt}
            WHERE parameter_id = {parameter.ParameterId}
            """, cancellationToken);
    }
}
