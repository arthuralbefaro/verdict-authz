using Microsoft.Extensions.DependencyInjection;
using Verdict.Modules.Decision.Application;
using Verdict.Modules.Decision.Contracts;

namespace Verdict.Modules.Decision;

public static class DecisionModule
{
    public static IServiceCollection AddDecisionModule(this IServiceCollection services)
    {
        services.AddScoped<IDecisionService, DecisionService>();
        return services;
    }
}
