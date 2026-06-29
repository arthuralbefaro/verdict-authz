using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Verdict.Modules.AccessModel;
using Verdict.Modules.AccessModel.Domain;
using Verdict.Modules.AccessModel.Persistence;
using Verdict.Modules.Audit;
using Verdict.Modules.Audit.Contracts;
using Verdict.Modules.Audit.Persistence;
using Verdict.SharedKernel;
using Xunit;

namespace Verdict.IntegrationTests;

[Collection(PostgresCollection.Name)]
public sealed class DecisionAuditTests
{
    private readonly PostgresFixture _postgres;

    public DecisionAuditTests(PostgresFixture postgres) => _postgres = postgres;

    [Fact]
    public async Task Every_decision_writes_exactly_one_matching_record()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var access = await BuildAccessProviderAsync(cancellationToken);
        await using var audit = BuildAuditProvider();
        var tenant = TenantId.New();
        await SeedGrantAsync(access, tenant, "alice", "read", "document", cancellationToken);

        await using var factory = new VerdictApiFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();

        var allow = await DecideAsync(client, tenant, "alice", "read", "document", cancellationToken);
        var deny = await DecideAsync(client, tenant, "bob", "read", "document", cancellationToken);

        AuditTenant(audit).Set(tenant);
        await using var scope = audit.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AuditDbContext>();

        var records = await dbContext.DecisionRecords.ToListAsync(cancellationToken);
        records.Count.ShouldBe(2);

        var allowRecord = records.Single(record => record.DecisionId == allow.DecisionId);
        allowRecord.Allowed.ShouldBeTrue();
        allowRecord.Reason.ShouldBe("AllowedByRole");
        allowRecord.Subject.ShouldBe("alice");
        allowRecord.Action.ShouldBe("read");
        allowRecord.ResourceType.ShouldBe("document");

        var denyRecord = records.Single(record => record.DecisionId == deny.DecisionId);
        denyRecord.Allowed.ShouldBeFalse();
        denyRecord.Reason.ShouldBe("DeniedNoAssignment");
        denyRecord.Subject.ShouldBe("bob");
    }

    [Fact]
    public async Task Records_cannot_be_updated_or_deleted_under_the_app_role()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var audit = BuildAuditProvider();
        var tenant = TenantId.New();
        await AppendRecordAsync(audit, tenant, Guid.NewGuid(), cancellationToken);

        await ShouldFailAsync(audit, tenant, "UPDATE audit.decision_records SET allowed = NOT allowed", cancellationToken);
        await ShouldFailAsync(audit, tenant, "DELETE FROM audit.decision_records", cancellationToken);

        AuditTenant(audit).Set(tenant);
        await using var scope = audit.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AuditDbContext>();
        var remaining = await dbContext.DecisionRecords.CountAsync(cancellationToken);
        remaining.ShouldBe(1);
    }

    [Fact]
    public async Task Appending_new_records_keeps_working()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var audit = BuildAuditProvider();
        var tenant = TenantId.New();

        await AppendRecordAsync(audit, tenant, Guid.NewGuid(), cancellationToken);
        await AppendRecordAsync(audit, tenant, Guid.NewGuid(), cancellationToken);

        AuditTenant(audit).Set(tenant);
        await using var scope = audit.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AuditDbContext>();
        (await dbContext.DecisionRecords.CountAsync(cancellationToken)).ShouldBe(2);
    }

    [Fact]
    public async Task Records_are_not_visible_to_another_tenant()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var audit = BuildAuditProvider();
        var tenantA = TenantId.New();
        var tenantB = TenantId.New();
        await AppendRecordAsync(audit, tenantA, Guid.NewGuid(), cancellationToken);

        AuditTenant(audit).Set(tenantB);
        await using var scope = audit.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AuditDbContext>();

        var visibleToB = await dbContext.DecisionRecords.IgnoreQueryFilters().CountAsync(cancellationToken);
        visibleToB.ShouldBe(0);
    }

    private async Task<ServiceProvider> BuildAccessProviderAsync(CancellationToken cancellationToken)
    {
        var services = new ServiceCollection();
        services.AddSingleton<ITenantContext>(new MutableTenantContext());
        services.AddAccessModelModule(_postgres.ConnectionString);
        var provider = services.BuildServiceProvider();
        await provider.ApplyAccessModelMigrationsAsync(cancellationToken);
        return provider;
    }

    private ServiceProvider BuildAuditProvider()
    {
        var services = new ServiceCollection();
        services.AddSingleton<ITenantContext>(new MutableTenantContext());
        services.AddAuditModule(_postgres.ConnectionString);
        return services.BuildServiceProvider();
    }

    private static MutableTenantContext AuditTenant(IServiceProvider provider) =>
        (MutableTenantContext)provider.GetRequiredService<ITenantContext>();

    private static async Task AppendRecordAsync(
        IServiceProvider provider,
        TenantId tenant,
        Guid decisionId,
        CancellationToken cancellationToken)
    {
        AuditTenant(provider).Set(tenant);
        await using var scope = provider.CreateAsyncScope();
        var writer = scope.ServiceProvider.GetRequiredService<IDecisionAuditWriter>();
        await writer.RecordAsync(
            new DecisionAuditEntry(tenant, "alice", "read", "document", true, "AllowedByRole", decisionId, DateTimeOffset.UtcNow),
            cancellationToken);
    }

    private static async Task ShouldFailAsync(
        IServiceProvider provider,
        TenantId tenant,
        string sql,
        CancellationToken cancellationToken)
    {
        AuditTenant(provider).Set(tenant);
        await using var scope = provider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AuditDbContext>();
        await Should.ThrowAsync<Exception>(async () => await dbContext.Database.ExecuteSqlRawAsync(sql, cancellationToken));
    }

    private static async Task SeedGrantAsync(
        IServiceProvider provider,
        TenantId tenant,
        string subject,
        string action,
        string resourceType,
        CancellationToken cancellationToken)
    {
        ((MutableTenantContext)provider.GetRequiredService<ITenantContext>()).Set(tenant);
        await using var scope = provider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AccessModelDbContext>();

        var roleId = RoleId.New();
        var permissionId = PermissionId.New();
        dbContext.Roles.Add(new Role(roleId, tenant, $"role-{Guid.NewGuid():N}"));
        dbContext.Permissions.Add(new Permission(permissionId, tenant, action, resourceType));
        dbContext.RolePermissions.Add(new RolePermission(tenant, roleId, permissionId));
        dbContext.Assignments.Add(new Assignment(AssignmentId.New(), tenant, new SubjectId(subject), roleId));

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private static async Task<DecisionResponse> DecideAsync(
        HttpClient client,
        TenantId tenant,
        string subject,
        string action,
        string resourceType,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/v1/decisions")
        {
            Content = JsonContent.Create(new { subject, action, resourceType }),
        };
        request.Headers.Add("X-Tenant-Id", tenant.Value.ToString());

        using var response = await client.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<DecisionResponse>(cancellationToken))!;
    }

    private sealed record DecisionResponse(bool Allowed, string Reason, Guid DecisionId, DateTimeOffset DecidedAt);
}
