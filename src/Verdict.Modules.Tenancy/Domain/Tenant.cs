using Verdict.SharedKernel;

namespace Verdict.Modules.Tenancy.Domain;

internal sealed class Tenant
{
    public Tenant(TenantId id, string name)
    {
        Id = id;
        Name = name;
    }

    public TenantId Id { get; private set; }

    public string Name { get; private set; }
}
