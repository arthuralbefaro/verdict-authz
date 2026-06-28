using System.Text;
using Testcontainers.PostgreSql;
using Xunit;

namespace Verdict.IntegrationTests;

public sealed class PostgresFixture : IAsyncLifetime
{
    private const string InitSql =
        """
        CREATE ROLE verdict_app WITH LOGIN PASSWORD 'verdict_app' NOSUPERUSER NOCREATEDB NOCREATEROLE;
        GRANT CREATE ON DATABASE verdict TO verdict_app;
        GRANT ALL ON SCHEMA public TO verdict_app;
        """;

    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17-alpine")
        .WithDatabase("verdict")
        .WithUsername("verdict")
        .WithPassword("verdict")
        .WithResourceMapping(Encoding.UTF8.GetBytes(InitSql), "/docker-entrypoint-initdb.d/01-init.sql")
        .Build();

    public string ConnectionString { get; private set; } = string.Empty;

    public async ValueTask InitializeAsync()
    {
        await _container.StartAsync();
        ConnectionString =
            $"Host={_container.Hostname};Port={_container.GetMappedPublicPort(5432)};Database=verdict;Username=verdict_app;Password=verdict_app";
    }

    public ValueTask DisposeAsync() => _container.DisposeAsync();
}

[CollectionDefinition(Name)]
public sealed class PostgresCollection : ICollectionFixture<PostgresFixture>
{
    public const string Name = "postgres";
}
