using Verdict.SharedKernel;

namespace Verdict.Api.Multitenancy;

internal sealed class ScopedTenantContext : ITenantContext
{
    private TenantId? _tenant;

    public bool HasTenant => _tenant.HasValue;

    public TenantId TenantId => _tenant ?? throw new InvalidOperationException("No tenant resolved in the current request.");

    public void Set(TenantId tenant) => _tenant = tenant;
}
