using System.Net;
using Shouldly;
using Xunit;

namespace Verdict.IntegrationTests;

[Collection(PostgresCollection.Name)]
public sealed class HealthEndpointTests : IAsyncLifetime
{
    private readonly PostgresFixture _postgres;
    private VerdictApiFactory _factory = null!;

    public HealthEndpointTests(PostgresFixture postgres) => _postgres = postgres;

    public ValueTask InitializeAsync()
    {
        _factory = new VerdictApiFactory(_postgres.ConnectionString);
        return ValueTask.CompletedTask;
    }

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Liveness_endpoint_reports_healthy()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/health/live", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Readiness_endpoint_reports_healthy_when_database_is_reachable()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/health/ready", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
