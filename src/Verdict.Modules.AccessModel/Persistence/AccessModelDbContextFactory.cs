using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Verdict.SharedKernel;

namespace Verdict.Modules.AccessModel.Persistence;

internal sealed class AccessModelDbContextFactory : IDesignTimeDbContextFactory<AccessModelDbContext>
{
    public AccessModelDbContext CreateDbContext(string[] args)
    {
        var connectionString =
            Environment.GetEnvironmentVariable("VERDICT_DESIGNTIME_CONNECTION")
            ?? "Host=localhost;Port=5433;Database=verdict;Username=verdict_app;Password=verdict_app";

        var options = new DbContextOptionsBuilder<AccessModelDbContext>()
            .UseNpgsql(connectionString, npgsql =>
                npgsql.MigrationsHistoryTable("__ef_migrations_history", AccessModelDbContext.Schema))
            .Options;

        return new AccessModelDbContext(options, new DesignTimeTenantContext());
    }

    private sealed class DesignTimeTenantContext : ITenantContext
    {
        public bool HasTenant => false;

        public TenantId TenantId => throw new InvalidOperationException("No tenant is resolved at design time.");
    }
}
