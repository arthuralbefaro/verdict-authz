using Verdict.SharedKernel;

namespace Verdict.Modules.AccessModel.Domain;

internal sealed class Assignment : ITenantOwned
{
    public Assignment(AssignmentId id, TenantId tenantId, SubjectId subjectId, RoleId roleId)
    {
        Id = id;
        TenantId = tenantId;
        SubjectId = subjectId;
        RoleId = roleId;
    }

    public AssignmentId Id { get; private set; }

    public TenantId TenantId { get; private set; }

    public SubjectId SubjectId { get; private set; }

    public RoleId RoleId { get; private set; }
}
