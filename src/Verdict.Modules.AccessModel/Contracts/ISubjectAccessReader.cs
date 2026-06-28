using Verdict.SharedKernel;

namespace Verdict.Modules.AccessModel.Contracts;

public interface ISubjectAccessReader
{
    Task<SubjectAccess> GetSubjectAccessAsync(
        TenantId tenant,
        SubjectId subject,
        CancellationToken cancellationToken = default);
}
