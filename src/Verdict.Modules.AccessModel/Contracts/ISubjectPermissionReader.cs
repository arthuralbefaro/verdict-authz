using Verdict.SharedKernel;

namespace Verdict.Modules.AccessModel.Contracts;

public interface ISubjectPermissionReader
{
    Task<IReadOnlySet<PermissionDescriptor>> GetPermissionsAsync(
        TenantId tenant,
        SubjectId subject,
        CancellationToken cancellationToken = default);
}
