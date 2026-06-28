using Microsoft.Extensions.DependencyInjection;

namespace Verdict.Modules.Audit;

public static class AuditModule
{
    public static IServiceCollection AddAuditModule(this IServiceCollection services) => services;
}
