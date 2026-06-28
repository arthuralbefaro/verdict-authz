# Verdict

Multi-tenant authorization service in C#/.NET. It answers one question — "can this subject perform this action on this resource, in this tenant?" — with a deterministic, explainable decision, and records every decision in an append-only, tamper-evident audit log.

This is a portfolio project built in phases. The foundation (Phase 0) and the RBAC domain with database-enforced multi-tenant isolation (Phase 1) are in place. The decision engine and the immutable audit chain come next — see [Roadmap](#roadmap).

## What it is

Authorization is easy to get almost right and hard to make trustworthy. Verdict focuses on the trustworthy part. The invariants it exists to prove, each landing in its own phase:

- Every decision, allow or deny, produces exactly one immutable record — the decision and the record are the same write.
- Tenant isolation: no query crosses tenants.
- Determinism: the same input and the same configuration always produce the same decision and the same reason.
- Default deny.
- The audit log is immutable: `UPDATE` and `DELETE` are blocked at the database level, and tampering breaks the hash chain.
- Revocation takes effect on future decisions.

There is no login, OAuth, SSO, token issuance, or UI anywhere in the project, in any phase. A subject arrives already resolved from the outside as an identifier.

## Stack

- C# on .NET 10 (LTS), targeting `net10.0`.
- ASP.NET Core minimal APIs.
- PostgreSQL with EF Core 10 (Npgsql) for configuration and management data.
- Raw SQL plus Postgres constraints and triggers for the parts that need strong guarantees — the audit log, in a later phase.
- Native OpenAPI with a Scalar UI.
- xUnit v3, Shouldly, and Testcontainers for tests.
- GitHub Actions for CI.

Package versions are centralized in `Directory.Packages.props`.

## Architecture

Verdict is a modular monolith: one deployable, composed of independent modules with enforced boundaries — not microservices, and not just folders. The domain modules are Tenancy, AccessModel, Decision, and Audit, alongside an API host and a shared kernel.

```
                       +------------------------------+
                       |          Verdict.Api         |   the only composition root:
                       |  host - endpoints - health   |   wires DI, migrations, endpoints
                       +---------------+--------------+
            +--------------+-----------+-------------+--------------+
            v              v           v             v              v
       +---------+  +------------+ +----------+ +----------+   each module is an
       | Tenancy |  | AccessModel| | Decision | |  Audit   |   independent library
       +----+----+  +-----+------+ +----+-----+ +----+-----+
            +--------------+-----------+-------------+
                                 v
                       +----------------------+
                       |  Verdict.SharedKernel |  identifiers, Result,
                       +----------------------+  module-facing contracts
```

What makes it modular rather than merely organized:

- Each module is its own class library.
- A module exposes one small composition seam (`AddXxxModule`) and keeps everything else `internal`. The host is the only caller.
- Modules never reach into each other's internals; they communicate only through public contracts in the shared kernel.
- The API host is the only composition root. It references the modules and wires them together — DI, migrations, endpoints.

The readiness check shows the seam at work. It aggregates `IReadinessProbe` implementations exposed by modules, so the host can report that the Tenancy database is reachable without ever seeing that module's `DbContext`.

EF Core owns the configuration and management data. The audit log, when it arrives, will be built on raw SQL with database-enforced immutability rather than EF. That split is deliberate, and showing it is part of the point.

### Layout

```
src/
  Verdict.Api               ASP.NET Core host and composition root
  Verdict.SharedKernel      TenantId, SubjectId, Result, ITenantContext, IReadinessProbe
  Verdict.Modules.Tenancy   Tenant, DbContext, migration
  Verdict.Modules.AccessModel   roles, permissions, assignments; tenant isolation
  Verdict.Modules.Decision      skeleton (decision engine later)
  Verdict.Modules.Audit         skeleton (immutable audit log later)
tests/
  Verdict.UnitTests
  Verdict.IntegrationTests  Testcontainers against a real Postgres
```

## Access model and tenant isolation

The AccessModel module holds a small RBAC model — roles, permissions, role-permission links, and subject-to-role assignments — all scoped by tenant. A subject is just an external identifier inside a tenant; there is no user management here. The module exposes one public contract, `ISubjectPermissionReader`, which the decision engine will consume in Phase 2.

Tenant isolation is enforced in depth, and the strongest layer lives in the database:

- A request carries its tenant in an `X-Tenant-Id` header; middleware resolves it into a scoped `ITenantContext`. With no tenant in context, tenant-owned data reads back empty and writes are refused — it fails closed.
- A global query filter scopes every read to the current tenant.
- A `SaveChanges` interceptor stamps the tenant on inserts and rejects any write whose tenant does not match the context — the half that a read filter cannot cover.
- PostgreSQL row-level security is the backstop. Every AccessModel table runs `FORCE ROW LEVEL SECURITY` with a policy keyed off a per-connection setting (`verdict.tenant_id`) that is set on each connection open. Isolation therefore holds even for raw SQL or an EF query with its filters ignored.

Row-level security only bites when the application connects as a non-superuser role — superusers and `BYPASSRLS` roles skip it, and `FORCE` is what makes it apply to the table owner. So the app connects as a dedicated non-superuser role, `verdict_app`, provisioned by a database init script; both migrations and runtime use it. The integration tests prove this adversarially: one tenant trying to read another's rows through raw SQL or `IgnoreQueryFilters`, or to write across tenants, all fail.

## Running locally

Prerequisites: the .NET 10 SDK and Docker.

```
docker compose up -d
dotnet run --project src/Verdict.Api
```

In Development the host applies migrations on startup. Once it is running:

- Scalar API reference: http://localhost:5080/scalar
- OpenAPI document: http://localhost:5080/openapi/v1.json
- Health: http://localhost:5080/health, plus `/health/live` and `/health/ready`

The connection string is under `ConnectionStrings:Verdict` in `src/Verdict.Api/appsettings.json` and can be overridden with the `ConnectionStrings__Verdict` environment variable. `docker compose` provisions the non-superuser `verdict_app` role through an init script, and the app connects as that role so row-level security applies.

## Testing

```
dotnet test
```

Unit tests cover pure domain primitives. Integration tests start a throwaway PostgreSQL with Testcontainers, apply the migrations, round-trip a tenant, exercise `/health` end to end through the real host with `WebApplicationFactory`, and prove tenant isolation adversarially against a real database. They depend only on a running Docker daemon, not on `docker compose`.

## Database and migrations

Each module owns its EF Core migrations and a dedicated Postgres schema (`tenancy`, `access_model`). The AccessModel migration also enables row-level security and creates the per-table isolation policies in raw SQL. A design-time factory lets the EF tools build a module's model without booting the host:

```
dotnet tool restore
dotnet ef migrations add <Name> \
  --project src/Verdict.Modules.Tenancy \
  --startup-project src/Verdict.Modules.Tenancy \
  --output-dir Persistence/Migrations
```

## Roadmap

Built in phases, and meant to stop at a publishable point once RBAC and the immutable audit chain are real and proven.

- Phase 0 — Foundation (done): modular skeleton, Postgres and the first migration, health and OpenAPI, a Testcontainers integration test, CI.
- Phase 1 — Tenancy and RBAC domain (done): roles, permissions, and assignments, with tenant isolation enforced in depth and backstopped by Postgres row-level security.
- Phase 2 — Deterministic, explainable decision engine behind `POST /v1/decisions` (current). Default deny, stable reason codes.
- Phase 3 — Append-only, hash-chained audit log with database-enforced immutability; decision and record written together.
- Phase 4 — A fixed, typed set of ABAC conditions (no DSL) and revocation.
- Phase 5 — Test hardening and a written case study.

The intended publication point is the end of Phase 3. ABAC is an optional extension, not a requirement, and not a place to grow a policy language.
