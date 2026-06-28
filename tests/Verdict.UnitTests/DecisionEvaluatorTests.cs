using Shouldly;
using Verdict.Modules.AccessModel.Contracts;
using Verdict.Modules.Decision.Contracts;
using Verdict.Modules.Decision.Domain;
using Xunit;

namespace Verdict.UnitTests;

public sealed class DecisionEvaluatorTests
{
    [Fact]
    public void Allows_when_a_permission_matches()
    {
        var access = new SubjectAccess(true, Set(new PermissionDescriptor("read", "document")));

        var outcome = DecisionEvaluator.Evaluate(new RequestedAccess("read", "document"), access);

        outcome.Allowed.ShouldBeTrue();
        outcome.Reason.ShouldBe(DecisionReason.AllowedByRole);
    }

    [Fact]
    public void Denies_with_no_assignment_when_the_subject_has_none()
    {
        var access = new SubjectAccess(false, Set());

        var outcome = DecisionEvaluator.Evaluate(new RequestedAccess("read", "document"), access);

        outcome.Allowed.ShouldBeFalse();
        outcome.Reason.ShouldBe(DecisionReason.DeniedNoAssignment);
    }

    [Fact]
    public void Denies_with_no_matching_permission_when_assigned_but_unmatched()
    {
        var access = new SubjectAccess(true, Set(new PermissionDescriptor("write", "report")));

        var outcome = DecisionEvaluator.Evaluate(new RequestedAccess("read", "document"), access);

        outcome.Allowed.ShouldBeFalse();
        outcome.Reason.ShouldBe(DecisionReason.DeniedNoMatchingPermission);
    }

    [Fact]
    public void Is_invariant_to_the_order_permissions_are_provided()
    {
        var permissions = new[]
        {
            new PermissionDescriptor("read", "document"),
            new PermissionDescriptor("write", "report"),
            new PermissionDescriptor("delete", "document"),
        };
        var requested = new RequestedAccess("write", "report");

        var ascending = DecisionEvaluator.Evaluate(requested, new SubjectAccess(true, permissions.ToHashSet()));
        var descending = DecisionEvaluator.Evaluate(requested, new SubjectAccess(true, permissions.Reverse().ToHashSet()));

        ascending.ShouldBe(descending);
        ascending.Reason.ShouldBe(DecisionReason.AllowedByRole);
    }

    private static IReadOnlySet<PermissionDescriptor> Set(params PermissionDescriptor[] permissions) =>
        permissions.ToHashSet();
}
