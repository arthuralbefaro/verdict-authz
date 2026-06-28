using Verdict.Modules.AccessModel.Contracts;
using Verdict.Modules.Decision.Contracts;

namespace Verdict.Modules.Decision.Domain;

internal static class DecisionEvaluator
{
    public static DecisionOutcome Evaluate(RequestedAccess requested, SubjectAccess subjectAccess)
    {
        var requestedPermission = new PermissionDescriptor(requested.Action, requested.ResourceType);

        if (subjectAccess.Permissions.Contains(requestedPermission))
        {
            return new DecisionOutcome(true, DecisionReason.AllowedByRole);
        }

        if (!subjectAccess.HasAnyAssignment)
        {
            return new DecisionOutcome(false, DecisionReason.DeniedNoAssignment);
        }

        return new DecisionOutcome(false, DecisionReason.DeniedNoMatchingPermission);
    }
}
