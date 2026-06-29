using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Verdict.Modules.Audit.Contracts;
using Verdict.Modules.Audit.Persistence;
using Verdict.SharedKernel;

namespace Verdict.Modules.Audit;

public static class AuditModule
{
    public static IServiceCollection AddAuditModule(this IServiceCollection services, string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.AddScoped<TenantGucConnectionInterceptor>();

        services.AddDbContext<AuditDbContext>((serviceProvider, options) =>
        {
            options.UseNpgsql(connectionString);
            options.AddInterceptors(serviceProvider.GetRequiredService<TenantGucConnectionInterceptor>());
        });

        services.AddScoped<IDecisionAuditWriter, DecisionAuditWriter>();
        services.AddScoped<IReadinessProbe, AuditReadinessProbe>();

        return services;
    }
}
