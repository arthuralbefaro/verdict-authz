using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Verdict.Modules.Tenancy;
using Verdict.Modules.Tenancy.Domain;
using Verdict.Modules.Tenancy.Persistence;
using Verdict.SharedKernel;
using Xunit;

namespace Verdict.IntegrationTests;

[Collection(PostgresCollection.Name)]
public sealed class TenancyRoundTripTests
{
    private readonly PostgresFixture _postgres;

    public TenancyRoundTripTests(PostgresFixture postgres) => _postgres = postgres;

    [Fact]
    public async Task Migrations_apply_and_a_tenant_round_trips()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        var services = new ServiceCollection();
        services.AddTenancyModule(_postgres.ConnectionString);
        await using var provider = services.BuildServiceProvider();

        await provider.ApplyTenancyMigrationsAsync(cancellationToken);

        var tenantId = TenantId.New();

        await using (var scope = provider.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<TenancyDbContext>();
            dbContext.Tenants.Add(new Tenant(tenantId, "Acme Corp"));
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<TenancyDbContext>();
            var loaded = await dbContext.Tenants.FindAsync([tenantId], cancellationToken);

            loaded.ShouldNotBeNull();
            loaded.Name.ShouldBe("Acme Corp");
        }
    }
}
