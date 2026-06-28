using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Verdict.SharedKernel;

namespace Verdict.Modules.AccessModel.Persistence;

internal sealed class TenantGucConnectionInterceptor : DbConnectionInterceptor
{
    private const string SetTenantSql = "SELECT set_config('verdict.tenant_id', @tenant, false)";

    private readonly ITenantContext _tenantContext;

    public TenantGucConnectionInterceptor(ITenantContext tenantContext) => _tenantContext = tenantContext;

    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
    {
        using var command = CreateCommand(connection);
        command.ExecuteNonQuery();
    }

    public override async Task ConnectionOpenedAsync(
        DbConnection connection,
        ConnectionEndEventData eventData,
        CancellationToken cancellationToken = default)
    {
        await using var command = CreateCommand(connection);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private DbCommand CreateCommand(DbConnection connection)
    {
        var command = connection.CreateCommand();
        command.CommandText = SetTenantSql;
        var parameter = command.CreateParameter();
        parameter.ParameterName = "tenant";
        parameter.Value = _tenantContext.HasTenant ? _tenantContext.TenantId.Value.ToString() : string.Empty;
        command.Parameters.Add(parameter);
        return command;
    }
}
