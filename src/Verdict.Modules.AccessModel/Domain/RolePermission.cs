using Verdict.SharedKernel;

namespace Verdict.Modules.AccessModel.Domain;

internal sealed class RolePermission : ITenantOwned
{
    public RolePermission(TenantId tenantId, RoleId roleId, PermissionId permissionId)
    {
        TenantId = tenantId;
        RoleId = roleId;
        PermissionId = permissionId;
    }

    public TenantId TenantId { get; private set; }

    public RoleId RoleId { get; private set; }

    public PermissionId PermissionId { get; private set; }
}
