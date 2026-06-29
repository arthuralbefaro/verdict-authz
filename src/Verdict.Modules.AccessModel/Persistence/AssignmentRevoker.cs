using Microsoft.EntityFrameworkCore;
using Verdict.Modules.AccessModel.Contracts;
using Verdict.Modules.AccessModel.Domain;
using Verdict.SharedKernel;

namespace Verdict.Modules.AccessModel.Persistence;

internal sealed class AssignmentRevoker : IAssignmentRevoker
{
    private readonly AccessModelDbContext _dbContext;

    public AssignmentRevoker(AccessModelDbContext dbContext) => _dbContext = dbContext;

    public async Task RevokeAsync(
        TenantId tenant,
        SubjectId subject,
        Guid roleId,
        CancellationToken cancellationToken = default)
    {
        var role = new RoleId(roleId);

        await _dbContext.Assignments
            .Where(assignment =>
                assignment.TenantId == tenant
                && assignment.SubjectId == subject
                && assignment.RoleId == role)
            .ExecuteDeleteAsync(cancellationToken);
    }
}
