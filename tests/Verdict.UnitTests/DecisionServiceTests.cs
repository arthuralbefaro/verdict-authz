using Shouldly;
using Verdict.Modules.AccessModel.Contracts;
using Verdict.Modules.Audit.Contracts;
using Verdict.Modules.Decision.Application;
using Verdict.Modules.Decision.Contracts;
using Verdict.SharedKernel;
using Xunit;

namespace Verdict.UnitTests;

public sealed class DecisionServiceTests
{
    [Fact]
    public async Task Writes_an_audit_entry_that_mirrors_the_decision()
    {
        var tenant = TenantId.New();
        var reader = new StubAccessReader(new SubjectAccess(true, new HashSet<PermissionDescriptor> { new("read", "document") }));
        var writer = new CapturingAuditWriter();
        var service = new DecisionService(reader, writer);

        var result = await service.DecideAsync(
            tenant,
            new DecisionRequest("alice", "read", "document"),
            TestContext.Current.CancellationToken);

        result.Allowed.ShouldBeTrue();

        writer.Captured.ShouldNotBeNull();
        var entry = writer.Captured!;
        entry.Tenant.ShouldBe(tenant);
        entry.Subject.ShouldBe("alice");
        entry.Action.ShouldBe("read");
        entry.ResourceType.ShouldBe("document");
        entry.Allowed.ShouldBe(result.Allowed);
        entry.Reason.ShouldBe(result.Reason.ToString());
        entry.DecisionId.ShouldBe(result.DecisionId);
        entry.DecidedAt.ShouldBe(result.DecidedAt);
    }

    [Fact]
    public async Task Does_not_emit_a_decision_when_the_audit_write_fails()
    {
        var tenant = TenantId.New();
        var reader = new StubAccessReader(new SubjectAccess(false, new HashSet<PermissionDescriptor>()));
        var writer = new ThrowingAuditWriter();
        var service = new DecisionService(reader, writer);

        await Should.ThrowAsync<InvalidOperationException>(async () =>
            await service.DecideAsync(
                tenant,
                new DecisionRequest("alice", "read", "document"),
                TestContext.Current.CancellationToken));
    }

    private sealed class StubAccessReader : ISubjectAccessReader
    {
        private readonly SubjectAccess _access;

        public StubAccessReader(SubjectAccess access) => _access = access;

        public Task<SubjectAccess> GetSubjectAccessAsync(
            TenantId tenant,
            SubjectId subject,
            CancellationToken cancellationToken = default) => Task.FromResult(_access);
    }

    private sealed class CapturingAuditWriter : IDecisionAuditWriter
    {
        public DecisionAuditEntry? Captured { get; private set; }

        public Task RecordAsync(DecisionAuditEntry entry, CancellationToken cancellationToken = default)
        {
            Captured = entry;
            return Task.CompletedTask;
        }
    }

    private sealed class ThrowingAuditWriter : IDecisionAuditWriter
    {
        public Task RecordAsync(DecisionAuditEntry entry, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("audit write failed");
    }
}
