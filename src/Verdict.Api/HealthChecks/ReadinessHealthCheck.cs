using Microsoft.Extensions.Diagnostics.HealthChecks;
using Verdict.SharedKernel;

namespace Verdict.Api.HealthChecks;

internal sealed class ReadinessHealthCheck : IHealthCheck
{
    private readonly IEnumerable<IReadinessProbe> _probes;

    public ReadinessHealthCheck(IEnumerable<IReadinessProbe> probes) => _probes = probes;

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        foreach (var probe in _probes)
        {
            if (!await probe.IsReadyAsync(cancellationToken))
            {
                return HealthCheckResult.Unhealthy($"Readiness probe '{probe.Name}' reported not ready.");
            }
        }

        return HealthCheckResult.Healthy();
    }
}
