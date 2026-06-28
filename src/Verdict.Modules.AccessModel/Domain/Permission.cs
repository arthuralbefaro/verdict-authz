using Verdict.SharedKernel;

namespace Verdict.Modules.AccessModel.Domain;

internal sealed class Permission : ITenantOwned
{
    public Permission(PermissionId id, TenantId tenantId, string action, string resourceType)
    {
        Id = id;
        TenantId = tenantId;
        Action = action;
        ResourceType = resourceType;
    }

    public PermissionId Id { get; private set; }

    public TenantId TenantId { get; private set; }

    public string Action { get; private set; }

    public string ResourceType { get; private set; }
}
