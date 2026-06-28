using Verdict.SharedKernel;

namespace Verdict.IntegrationTests;

internal sealed class MutableTenantContext : ITenantContext
{
    private TenantId? _tenant;

    public bool HasTenant => _tenant.HasValue;

    public TenantId TenantId => _tenant ?? throw new InvalidOperationException("No tenant set in the test context.");

    public void Set(TenantId tenant) => _tenant = tenant;
}
