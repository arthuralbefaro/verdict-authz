using Shouldly;
using Verdict.Modules.AccessModel.Domain;
using Verdict.SharedKernel;
using Xunit;

namespace Verdict.UnitTests;

public sealed class AccessModelDomainTests
{
    [Fact]
    public void RoleId_rejects_the_empty_guid()
    {
        Should.Throw<ArgumentException>(() => new RoleId(Guid.Empty));
    }

    [Fact]
    public void PermissionId_rejects_the_empty_guid()
    {
        Should.Throw<ArgumentException>(() => new PermissionId(Guid.Empty));
    }

    [Fact]
    public void AssignmentId_rejects_the_empty_guid()
    {
        Should.Throw<ArgumentException>(() => new AssignmentId(Guid.Empty));
    }

    [Fact]
    public void Role_carries_its_tenant()
    {
        var tenant = TenantId.New();

        var role = new Role(RoleId.New(), tenant, "admin");

        role.TenantId.ShouldBe(tenant);
        role.Name.ShouldBe("admin");
    }

    [Fact]
    public void Assignment_links_a_subject_to_a_role_within_a_tenant()
    {
        var tenant = TenantId.New();
        var roleId = RoleId.New();
        var subject = new SubjectId("user-1");

        var assignment = new Assignment(AssignmentId.New(), tenant, subject, roleId);

        assignment.TenantId.ShouldBe(tenant);
        assignment.SubjectId.ShouldBe(subject);
        assignment.RoleId.ShouldBe(roleId);
    }
}
