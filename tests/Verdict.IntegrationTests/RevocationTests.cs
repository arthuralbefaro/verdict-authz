using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Verdict.Modules.AccessModel;
using Verdict.Modules.AccessModel.Domain;
using Verdict.Modules.AccessModel.Persistence;
using Verdict.Modules.Audit;
using Verdict.Modules.Audit.Persistence;
using Verdict.SharedKernel;
using Xunit;

namespace Verdict.IntegrationTests;

[Collection(PostgresCollection.Name)]
public sealed class RevocationTests
{
    private readonly PostgresFixture _postgres;

    public RevocationTests(PostgresFixture postgres) => _postgres = postgres;

    [Fact]
    public async Task Revoking_flips_the_next_decision_and_the_audit_keeps_both()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var access = await BuildAccessProviderAsync(cancellationToken);
        await using var audit = BuildAuditProvider();
        var tenant = TenantId.New();
        var roleId = await SeedGrantAsync(access, tenant, "alice", "read", "document", cancellationToken);

        await using var factory = new VerdictApiFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();

        var allowed = await DecideAsync(client, tenant, "alice", "read", "document", cancellationToken);
        allowed.Allowed.ShouldBeTrue();
        allowed.Reason.ShouldBe("AllowedByRole");

        var revokeStatus = await RevokeAsync(client, tenant, "alice", roleId, cancellationToken);
        revokeStatus.ShouldBe(HttpStatusCode.NoContent);

        var denied = await DecideAsync(client, tenant, "alice", "read", "document", cancellationToken);
        denied.Allowed.ShouldBeFalse();
        denied.Reason.ShouldBe("DeniedNoAssignment");

        AuditTenant(audit).Set(tenant);
        await using var scope = audit.CreateAsyncScope();
        var auditDb = scope.ServiceProvider.GetRequiredService<AuditDbContext>();
        var records = await auditDb.DecisionRecords.ToListAsync(cancellationToken);

        records.Count.ShouldBe(2);
        records.Select(record => record.DecisionId)
            .ShouldBe(new[] { allowed.DecisionId, denied.DecisionId }, ignoreOrder: true);
        records.Single(record => record.DecisionId == allowed.DecisionId).Allowed.ShouldBeTrue();
        records.Single(record => record.DecisionId == denied.DecisionId).Allowed.ShouldBeFalse();
    }

    [Fact]
    public async Task Revoking_a_missing_assignment_is_an_idempotent_no_op()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var tenant = TenantId.New();

        await using var factory = new VerdictApiFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();

        var status = await RevokeAsync(client, tenant, "nobody", Guid.NewGuid(), cancellationToken);

        status.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task A_tenant_cannot_revoke_another_tenants_assignment_through_the_endpoint()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var access = await BuildAccessProviderAsync(cancellationToken);
        var tenantA = TenantId.New();
        var tenantB = TenantId.New();
        var roleInB = await SeedGrantAsync(access, tenantB, "alice", "read", "document", cancellationToken);

        await using var factory = new VerdictApiFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();

        var status = await RevokeAsync(client, tenantA, "alice", roleInB, cancellationToken);
        status.ShouldBe(HttpStatusCode.NoContent);

        var decisionInB = await DecideAsync(client, tenantB, "alice", "read", "document", cancellationToken);
        decisionInB.Allowed.ShouldBeTrue();
    }

    [Fact]
    public async Task Raw_sql_revocation_cannot_reach_another_tenants_assignment()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var access = await BuildAccessProviderAsync(cancellationToken);
        var tenantA = TenantId.New();
        var tenantB = TenantId.New();
        await SeedGrantAsync(access, tenantB, "alice", "read", "document", cancellationToken);

        AuditTenant(access).Set(tenantA);
        await using (var scope = access.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AccessModelDbContext>();
            var deleted = await dbContext.Database.ExecuteSqlRawAsync(
                "DELETE FROM access_model.assignments WHERE subject_id = 'alice'",
                cancellationToken);
            deleted.ShouldBe(0);
        }

        await using var factory = new VerdictApiFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        var decisionInB = await DecideAsync(client, tenantB, "alice", "read", "document", cancellationToken);
        decisionInB.Allowed.ShouldBeTrue();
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

    private static async Task<Guid> SeedGrantAsync(
        IServiceProvider provider,
        TenantId tenant,
        string subject,
        string action,
        string resourceType,
        CancellationToken cancellationToken)
    {
        AuditTenant(provider).Set(tenant);
        await using var scope = provider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AccessModelDbContext>();

        var roleId = RoleId.New();
        var permissionId = PermissionId.New();
        dbContext.Roles.Add(new Role(roleId, tenant, $"role-{Guid.NewGuid():N}"));
        dbContext.Permissions.Add(new Permission(permissionId, tenant, action, resourceType));
        dbContext.RolePermissions.Add(new RolePermission(tenant, roleId, permissionId));
        dbContext.Assignments.Add(new Assignment(AssignmentId.New(), tenant, new SubjectId(subject), roleId));
        await dbContext.SaveChangesAsync(cancellationToken);

        return roleId.Value;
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

    private static async Task<HttpStatusCode> RevokeAsync(
        HttpClient client,
        TenantId tenant,
        string subject,
        Guid roleId,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Delete, $"/v1/subjects/{subject}/roles/{roleId}");
        request.Headers.Add("X-Tenant-Id", tenant.Value.ToString());

        using var response = await client.SendAsync(request, cancellationToken);
        return response.StatusCode;
    }

    private sealed record DecisionResponse(bool Allowed, string Reason, Guid DecisionId, DateTimeOffset DecidedAt);
}
