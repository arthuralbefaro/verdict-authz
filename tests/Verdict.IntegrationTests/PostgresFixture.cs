using System.Text;
using Testcontainers.PostgreSql;
using Xunit;

namespace Verdict.IntegrationTests;

public sealed class PostgresFixture : IAsyncLifetime
{
    private const string CreateAppRoleSql =
        """
        CREATE ROLE verdict_app WITH LOGIN PASSWORD 'verdict_app' NOSUPERUSER NOCREATEDB NOCREATEROLE;
        GRANT CREATE ON DATABASE verdict TO verdict_app;
        GRANT ALL ON SCHEMA public TO verdict_app;
        """;

    private const string CreateAuditLogSql =
        """
        CREATE SCHEMA audit;

        CREATE TABLE audit.decision_records (
            decision_id uuid NOT NULL PRIMARY KEY,
            tenant_id uuid NOT NULL,
            subject character varying(200) NOT NULL,
            action character varying(200) NOT NULL,
            resource_type character varying(200) NOT NULL,
            allowed boolean NOT NULL,
            reason character varying(100) NOT NULL,
            decided_at timestamp with time zone NOT NULL
        );

        ALTER TABLE audit.decision_records ENABLE ROW LEVEL SECURITY;

        CREATE POLICY tenant_isolation ON audit.decision_records
            USING (tenant_id = NULLIF(current_setting('verdict.tenant_id', true), '')::uuid)
            WITH CHECK (tenant_id = NULLIF(current_setting('verdict.tenant_id', true), '')::uuid);

        CREATE FUNCTION audit.reject_mutation() RETURNS trigger AS $$
        BEGIN
            RAISE EXCEPTION 'audit.decision_records is append-only';
        END;
        $$ LANGUAGE plpgsql;

        CREATE TRIGGER decision_records_immutable
            BEFORE UPDATE OR DELETE ON audit.decision_records
            FOR EACH ROW EXECUTE FUNCTION audit.reject_mutation();

        GRANT USAGE ON SCHEMA audit TO verdict_app;
        GRANT INSERT, SELECT ON audit.decision_records TO verdict_app;
        """;

    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17-alpine")
        .WithDatabase("verdict")
        .WithUsername("verdict")
        .WithPassword("verdict")
        .WithResourceMapping(Encoding.UTF8.GetBytes(CreateAppRoleSql), "/docker-entrypoint-initdb.d/01-create-app-role.sql")
        .WithResourceMapping(Encoding.UTF8.GetBytes(CreateAuditLogSql), "/docker-entrypoint-initdb.d/02-audit-log.sql")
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
