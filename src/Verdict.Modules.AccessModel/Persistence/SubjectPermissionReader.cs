using Microsoft.EntityFrameworkCore;
using Verdict.Modules.AccessModel.Contracts;
using Verdict.SharedKernel;

namespace Verdict.Modules.AccessModel.Persistence;

internal sealed class SubjectPermissionReader : ISubjectPermissionReader
{
    private readonly AccessModelDbContext _dbContext;

    public SubjectPermissionReader(AccessModelDbContext dbContext) => _dbContext = dbContext;

    public async Task<IReadOnlySet<PermissionDescriptor>> GetPermissionsAsync(
        TenantId tenant,
        SubjectId subject,
        CancellationToken cancellationToken = default)
    {
        var query =
            from assignment in _dbContext.Assignments
            where assignment.TenantId == tenant && assignment.SubjectId == subject
            join rolePermission in _dbContext.RolePermissions on assignment.RoleId equals rolePermission.RoleId
            join permission in _dbContext.Permissions on rolePermission.PermissionId equals permission.Id
            select new PermissionDescriptor(permission.Action, permission.ResourceType);

        var permissions = await query.Distinct().ToListAsync(cancellationToken);

        return permissions.ToHashSet();
    }
}
