using Microsoft.EntityFrameworkCore;
using Verdict.Modules.AccessModel.Contracts;
using Verdict.SharedKernel;

namespace Verdict.Modules.AccessModel.Persistence;

internal sealed class SubjectAccessReader : ISubjectAccessReader
{
    private readonly AccessModelDbContext _dbContext;

    public SubjectAccessReader(AccessModelDbContext dbContext) => _dbContext = dbContext;

    public async Task<SubjectAccess> GetSubjectAccessAsync(
        TenantId tenant,
        SubjectId subject,
        CancellationToken cancellationToken = default)
    {
        var hasAnyAssignment = await _dbContext.Assignments
            .AnyAsync(assignment => assignment.TenantId == tenant && assignment.SubjectId == subject, cancellationToken);

        var permissions = await (
                from assignment in _dbContext.Assignments
                where assignment.TenantId == tenant && assignment.SubjectId == subject
                join rolePermission in _dbContext.RolePermissions on assignment.RoleId equals rolePermission.RoleId
                join permission in _dbContext.Permissions on rolePermission.PermissionId equals permission.Id
                orderby permission.Action, permission.ResourceType
                select new PermissionDescriptor(permission.Action, permission.ResourceType))
            .Distinct()
            .ToListAsync(cancellationToken);

        return new SubjectAccess(hasAnyAssignment, permissions.ToHashSet());
    }
}
