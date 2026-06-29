using Verdict.SharedKernel;

namespace Verdict.Modules.AccessModel.Contracts;

public interface IAssignmentRevoker
{
    Task RevokeAsync(
        TenantId tenant,
        SubjectId subject,
        Guid roleId,
        CancellationToken cancellationToken = default);
}
