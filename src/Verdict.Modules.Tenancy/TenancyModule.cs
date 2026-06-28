using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Verdict.Modules.Tenancy.Persistence;
using Verdict.SharedKernel;

namespace Verdict.Modules.Tenancy;

public static class TenancyModule
{
    public static IServiceCollection AddTenancyModule(this IServiceCollection services, string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.AddDbContext<TenancyDbContext>(options =>
            options.UseNpgsql(connectionString, npgsql =>
                npgsql.MigrationsHistoryTable("__ef_migrations_history", TenancyDbContext.Schema)));

        services.AddScoped<IReadinessProbe, TenancyReadinessProbe>();

        return services;
    }

    public static async Task ApplyTenancyMigrationsAsync(
        this IServiceProvider services,
        CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<TenancyDbContext>();
        await dbContext.Database.MigrateAsync(cancellationToken);
    }
}
