using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Verdict.Modules.AccessModel;
using Verdict.Modules.AccessModel.Domain;
using Verdict.Modules.AccessModel.Persistence;
using Verdict.SharedKernel;
using Xunit;

namespace Verdict.IntegrationTests;

[Collection(PostgresCollection.Name)]
public sealed class TenantIsolationTests
{
    private readonly PostgresFixture _postgres;

    public TenantIsolationTests(PostgresFixture postgres) => _postgres = postgres;

    [Fact]
    public async Task Reads_only_return_the_current_tenants_rows()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var provider = await BuildProviderAsync(cancellationToken);
        var tenantA = TenantId.New();
        var tenantB = TenantId.New();
        await SeedRoleAsync(provider, tenantA, "admin", cancellationToken);
        await SeedRoleAsync(provider, tenantB, "admin", cancellationToken);

        TenantOf(provider).Set(tenantA);
        await using var scope = provider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AccessModelDbContext>();

        var roles = await dbContext.Roles.ToListAsync(cancellationToken);

        roles.ShouldHaveSingleItem().TenantId.ShouldBe(tenantA);
    }

    [Fact]
    public async Task Ignoring_query_filters_still_cannot_reach_another_tenant()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var provider = await BuildProviderAsync(cancellationToken);
        var tenantA = TenantId.New();
        var tenantB = TenantId.New();
        await SeedRoleAsync(provider, tenantA, "admin", cancellationToken);
        await SeedRoleAsync(provider, tenantB, "admin", cancellationToken);

        TenantOf(provider).Set(tenantA);
        await using var scope = provider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AccessModelDbContext>();

        var roles = await dbContext.Roles.IgnoreQueryFilters().ToListAsync(cancellationToken);

        roles.ShouldAllBe(role => role.TenantId == tenantA);
    }

    [Fact]
    public async Task Raw_sql_is_constrained_by_row_level_security()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var provider = await BuildProviderAsync(cancellationToken);
        var tenantA = TenantId.New();
        var tenantB = TenantId.New();
        await SeedRoleAsync(provider, tenantA, "admin", cancellationToken);
        await SeedRoleAsync(provider, tenantA, "auditor", cancellationToken);
        await SeedRoleAsync(provider, tenantB, "admin", cancellationToken);

        TenantOf(provider).Set(tenantA);
        await using var scope = provider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AccessModelDbContext>();

        var visibleRoles = await dbContext.Database
            .SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM access_model.roles")
            .SingleAsync(cancellationToken);

        visibleRoles.ShouldBe(2);
    }

    [Fact]
    public async Task Writing_a_row_for_another_tenant_is_rejected()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var provider = await BuildProviderAsync(cancellationToken);
        var tenantA = TenantId.New();
        var tenantB = TenantId.New();

        TenantOf(provider).Set(tenantA);
        await using var scope = provider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AccessModelDbContext>();
        dbContext.Roles.Add(new Role(RoleId.New(), tenantB, "smuggled"));

        await Should.ThrowAsync<InvalidOperationException>(
            async () => await dbContext.SaveChangesAsync(cancellationToken));
    }

    [Fact]
    public async Task Role_names_are_unique_within_a_tenant_but_free_across_tenants()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var provider = await BuildProviderAsync(cancellationToken);
        var tenantA = TenantId.New();
        var tenantB = TenantId.New();

        await SeedRoleAsync(provider, tenantA, "admin", cancellationToken);
        await SeedRoleAsync(provider, tenantB, "admin", cancellationToken);

        TenantOf(provider).Set(tenantA);
        await using var scope = provider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AccessModelDbContext>();
        dbContext.Roles.Add(new Role(RoleId.New(), tenantA, "admin"));

        await Should.ThrowAsync<DbUpdateException>(
            async () => await dbContext.SaveChangesAsync(cancellationToken));
    }

    private async Task<ServiceProvider> BuildProviderAsync(CancellationToken cancellationToken)
    {
        var services = new ServiceCollection();
        services.AddSingleton<ITenantContext>(new MutableTenantContext());
        services.AddAccessModelModule(_postgres.ConnectionString);
        var provider = services.BuildServiceProvider();
        await provider.ApplyAccessModelMigrationsAsync(cancellationToken);
        return provider;
    }

    private static MutableTenantContext TenantOf(IServiceProvider provider) =>
        (MutableTenantContext)provider.GetRequiredService<ITenantContext>();

    private static async Task SeedRoleAsync(
        IServiceProvider provider,
        TenantId tenantId,
        string name,
        CancellationToken cancellationToken)
    {
        TenantOf(provider).Set(tenantId);
        await using var scope = provider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AccessModelDbContext>();
        dbContext.Roles.Add(new Role(RoleId.New(), tenantId, name));
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
