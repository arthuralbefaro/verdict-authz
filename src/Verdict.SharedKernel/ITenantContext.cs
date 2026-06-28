namespace Verdict.SharedKernel;

public interface ITenantContext
{
    bool HasTenant { get; }

    TenantId TenantId { get; }
}
