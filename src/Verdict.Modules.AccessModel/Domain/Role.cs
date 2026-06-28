using Verdict.SharedKernel;

namespace Verdict.Modules.AccessModel.Domain;

internal sealed class Role : ITenantOwned
{
    public Role(RoleId id, TenantId tenantId, string name)
    {
        Id = id;
        TenantId = tenantId;
        Name = name;
    }

    public RoleId Id { get; private set; }

    public TenantId TenantId { get; private set; }

    public string Name { get; private set; }
}
