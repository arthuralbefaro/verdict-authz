namespace Verdict.Modules.AccessModel.Contracts;

public sealed record SubjectAccess(bool HasAnyAssignment, IReadOnlySet<PermissionDescriptor> Permissions);
