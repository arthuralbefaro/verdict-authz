namespace Verdict.SharedKernel;

public interface ITenantOwned
{
    TenantId TenantId { get; }
}
