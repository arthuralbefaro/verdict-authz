using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Verdict.Modules.AccessModel.Contracts;
using Verdict.Modules.AccessModel.Persistence;
using Verdict.SharedKernel;

namespace Verdict.Modules.AccessModel;

public static class AccessModelModule
{
    public static IServiceCollection AddAccessModelModule(this IServiceCollection services, string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.AddScoped<TenantSaveChangesInterceptor>();
        services.AddScoped<TenantGucConnectionInterceptor>();

        services.AddDbContext<AccessModelDbContext>((serviceProvider, options) =>
        {
            options.UseNpgsql(connectionString, npgsql =>
                npgsql.MigrationsHistoryTable("__ef_migrations_history", AccessModelDbContext.Schema));
            options.AddInterceptors(
                serviceProvider.GetRequiredService<TenantSaveChangesInterceptor>(),
                serviceProvider.GetRequiredService<TenantGucConnectionInterceptor>());
        });

        services.AddScoped<ISubjectAccessReader, SubjectAccessReader>();
        services.AddScoped<IAssignmentRevoker, AssignmentRevoker>();
        services.AddScoped<IReadinessProbe, AccessModelReadinessProbe>();

        return services;
    }

    public static async Task ApplyAccessModelMigrationsAsync(
        this IServiceProvider services,
        CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AccessModelDbContext>();
        await dbContext.Database.MigrateAsync(cancellationToken);
    }
}
