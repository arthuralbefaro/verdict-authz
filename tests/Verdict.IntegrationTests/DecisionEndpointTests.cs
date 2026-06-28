using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Verdict.Modules.AccessModel;
using Verdict.Modules.AccessModel.Domain;
using Verdict.Modules.AccessModel.Persistence;
using Verdict.SharedKernel;
using Xunit;

namespace Verdict.IntegrationTests;

[Collection(PostgresCollection.Name)]
public sealed class DecisionEndpointTests
{
    private readonly PostgresFixture _postgres;

    public DecisionEndpointTests(PostgresFixture postgres) => _postgres = postgres;

    [Fact]
    public async Task Allows_when_the_subject_has_a_matching_permission()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var seed = await BuildSeedProviderAsync(cancellationToken);
        var tenant = TenantId.New();
        await SeedGrantAsync(seed, tenant, "alice", "read", "document", cancellationToken);

        await using var factory = new VerdictApiFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();

        var response = await DecideAsync(client, tenant, "alice", "read", "document", cancellationToken);

        response.Allowed.ShouldBeTrue();
        response.Reason.ShouldBe("AllowedByRole");
        response.DecisionId.ShouldNotBe(Guid.Empty);
    }

    [Fact]
    public async Task Denies_with_no_assignment_for_an_unknown_subject()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var seed = await BuildSeedProviderAsync(cancellationToken);
        var tenant = TenantId.New();
        await SeedGrantAsync(seed, tenant, "alice", "read", "document", cancellationToken);

        await using var factory = new VerdictApiFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();

        var response = await DecideAsync(client, tenant, "bob", "read", "document", cancellationToken);

        response.Allowed.ShouldBeFalse();
        response.Reason.ShouldBe("DeniedNoAssignment");
    }

    [Fact]
    public async Task Denies_with_no_matching_permission_when_the_grant_does_not_cover_the_request()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var seed = await BuildSeedProviderAsync(cancellationToken);
        var tenant = TenantId.New();
        await SeedGrantAsync(seed, tenant, "alice", "read", "document", cancellationToken);

        await using var factory = new VerdictApiFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();

        var response = await DecideAsync(client, tenant, "alice", "delete", "document", cancellationToken);

        response.Allowed.ShouldBeFalse();
        response.Reason.ShouldBe("DeniedNoMatchingPermission");
    }

    [Fact]
    public async Task Is_deterministic_across_repeated_requests()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var seed = await BuildSeedProviderAsync(cancellationToken);
        var tenant = TenantId.New();
        await SeedGrantAsync(seed, tenant, "alice", "read", "document", cancellationToken);

        await using var factory = new VerdictApiFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();

        var outcomes = new List<(bool Allowed, string Reason)>();
        for (var i = 0; i < 5; i++)
        {
            var response = await DecideAsync(client, tenant, "alice", "read", "document", cancellationToken);
            outcomes.Add((response.Allowed, response.Reason));
        }

        outcomes.Distinct().ShouldHaveSingleItem().ShouldBe((true, "AllowedByRole"));
    }

    [Fact]
    public async Task Does_not_leak_grants_across_tenants()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var seed = await BuildSeedProviderAsync(cancellationToken);
        var tenantA = TenantId.New();
        var tenantB = TenantId.New();
        await SeedGrantAsync(seed, tenantA, "alice", "read", "document", cancellationToken);

        await using var factory = new VerdictApiFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();

        var inA = await DecideAsync(client, tenantA, "alice", "read", "document", cancellationToken);
        var inB = await DecideAsync(client, tenantB, "alice", "read", "document", cancellationToken);

        inA.Allowed.ShouldBeTrue();
        inB.Allowed.ShouldBeFalse();
        inB.Reason.ShouldBe("DeniedNoAssignment");
    }

    [Fact]
    public async Task Keeps_tenants_isolated_when_a_single_pooled_connection_is_reused()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var seed = await BuildSeedProviderAsync(cancellationToken);
        var tenantA = TenantId.New();
        var tenantB = TenantId.New();
        await SeedGrantAsync(seed, tenantA, "alice", "read", "document", cancellationToken);

        var pooledConnectionString = _postgres.ConnectionString + ";Maximum Pool Size=1;Minimum Pool Size=1";
        await using var factory = new VerdictApiFactory(pooledConnectionString);
        using var client = factory.CreateClient();

        for (var i = 0; i < 10; i++)
        {
            var inA = await DecideAsync(client, tenantA, "alice", "read", "document", cancellationToken);
            var inB = await DecideAsync(client, tenantB, "alice", "read", "document", cancellationToken);

            inA.Allowed.ShouldBeTrue();
            inB.Allowed.ShouldBeFalse();
        }
    }

    [Fact]
    public async Task Rejects_a_request_without_a_tenant_header()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var factory = new VerdictApiFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();

        using var request = new HttpRequestMessage(HttpMethod.Post, "/v1/decisions")
        {
            Content = JsonContent.Create(new { subject = "alice", action = "read", resourceType = "document" }),
        };
        using var response = await client.SendAsync(request, cancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    private async Task<ServiceProvider> BuildSeedProviderAsync(CancellationToken cancellationToken)
    {
        var services = new ServiceCollection();
        services.AddSingleton<ITenantContext>(new MutableTenantContext());
        services.AddAccessModelModule(_postgres.ConnectionString);
        var provider = services.BuildServiceProvider();
        await provider.ApplyAccessModelMigrationsAsync(cancellationToken);
        return provider;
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
