# Verdict

Multi-tenant authorization service in C#/.NET. It answers one question — "can this subject perform this action on this resource, in this tenant?" — with a deterministic, explainable decision, and records every decision in an append-only, immutable audit log.

This is a portfolio project built in phases. The foundation (Phase 0), the RBAC domain with database-enforced multi-tenant isolation (Phase 1), the deterministic decision engine (Phase 2), and the append-only decision audit log (Phase 3) are in place — see [Roadmap](#roadmap).

## What it is

Authorization is easy to get almost right and hard to make trustworthy. Verdict focuses on the trustworthy part. The invariants it exists to prove, each landing in its own phase:

- Every decision, allow or deny, produces exactly one immutable record — the decision and the record are the same write.
- Tenant isolation: no query crosses tenants.
- Determinism: the same input and the same configuration always produce the same decision and the same reason.
- Default deny.
- The audit log is append-only and immutable: `UPDATE` and `DELETE` are blocked at the database level.
- Revocation takes effect on future decisions.

There is no login, OAuth, SSO, token issuance, or UI anywhere in the project, in any phase. A subject arrives already resolved from the outside as an identifier.

## Stack

- C# on .NET 10 (LTS), targeting `net10.0`.
- ASP.NET Core minimal APIs.
- PostgreSQL with EF Core 10 (Npgsql) for configuration and management data.
- Raw SQL plus Postgres constraints and triggers for the parts that need strong guarantees, such as the immutable audit log.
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

EF Core owns the configuration and management data. The audit log's immutability is built on raw SQL and Postgres ownership rather than EF. That split is deliberate, and showing it is part of the point.

### Layout

```
src/
  Verdict.Api               ASP.NET Core host and composition root
  Verdict.SharedKernel      TenantId, SubjectId, Result, ITenantContext, IReadinessProbe
  Verdict.Modules.Tenancy   Tenant, DbContext, migration
  Verdict.Modules.AccessModel   roles, permissions, assignments; tenant isolation
  Verdict.Modules.Decision      deterministic, explainable decision engine
  Verdict.Modules.Audit         append-only, immutable decision audit log
tests/
  Verdict.UnitTests
  Verdict.IntegrationTests  Testcontainers against a real Postgres
```

## Access model and tenant isolation

The AccessModel module holds a small RBAC model — roles, permissions, role-permission links, and subject-to-role assignments — all scoped by tenant. A subject is just an external identifier inside a tenant; there is no user management here. The module exposes one public contract, `ISubjectAccessReader`, which the decision engine consumes.

Tenant isolation is enforced in depth, and the strongest layer lives in the database:

- A request carries its tenant in an `X-Tenant-Id` header; middleware resolves it into a scoped `ITenantContext`. With no tenant in context, tenant-owned data reads back empty and writes are refused — it fails closed.
- A global query filter scopes every read to the current tenant.
- A `SaveChanges` interceptor stamps the tenant on inserts and rejects any write whose tenant does not match the context — the half that a read filter cannot cover.
- PostgreSQL row-level security is the backstop. Every AccessModel table runs `FORCE ROW LEVEL SECURITY` with a policy keyed off a per-connection setting (`verdict.tenant_id`) that is set on each connection open. Isolation therefore holds even for raw SQL or an EF query with its filters ignored.

Row-level security only bites when the application connects as a non-superuser role — superusers and `BYPASSRLS` roles skip it, and `FORCE` is what makes it apply to the table owner. So the app connects as a dedicated non-superuser role, `verdict_app`, provisioned by a database init script; both migrations and runtime use it. The integration tests prove this adversarially: one tenant trying to read another's rows through raw SQL or `IgnoreQueryFilters`, or to write across tenants, all fail.

## Decision engine

The Decision module answers `(subject, action, resourceType)` within a tenant with an allow or deny plus a reason. Two properties matter more than the answer itself, and the tests exist to hold them.

Determinism: the evaluation core is a pure function of the request and the subject's access — no clock, identity, or randomness reaches the judgment. Those live only in the response envelope (`decisionId`, `decidedAt`). Queries that feed a decision are explicitly ordered, and the core works over a set, so iteration order cannot change the outcome.

Explainability: every decision, allow or deny, carries a reason from a closed enum.

- `AllowedByRole` — a role assigned to the subject grants the requested permission.
- `DeniedNoAssignment` — the subject has no role assignment in the tenant.
- `DeniedNoMatchingPermission` — the subject is assigned roles, but none grant the request.

The precedence is total: a matching permission allows; otherwise the absence of any assignment is reported before the absence of a matching permission. Default deny is the fallthrough — anything not explicitly allowed is denied.

The endpoint is `POST /v1/decisions`. The tenant comes only from the `X-Tenant-Id` header (a missing or invalid tenant is a 400, never an allow); the body carries `subject`, `action`, `resourceType`, and an optional `resourceId` reserved for Phase 4 and unused in the decision. The response is `{ allowed, reason, decisionId, decidedAt }` — the same shape that is persisted as the audit record.

## Audit log

Every decision is written to an append-only log in the same unit of work that produces it: the decision is only emitted if its record commits, so "one decision, exactly one record" is an invariant rather than an intention. The record holds what the decision was — tenant, subject, action, resource type, allowed, reason, decision id, and timestamp — the same shape the endpoint returns.

Immutability is enforced in the database, not trusted to the application. The audit table is owned by a privileged bootstrap role; the application connects as `verdict_app`, which is granted only `INSERT` and `SELECT`, and a `BEFORE UPDATE OR DELETE` trigger raises on any mutation. Because `verdict_app` does not own the table, it cannot drop the trigger or grant itself more — the application role is genuinely held to append-only. The same row-level security as the other modules keeps one tenant's records invisible to another.

What this gives you: a tenant cannot modify or delete its audit history through the application or its database role. What it does not give you: detection of tampering by a principal with privileged, direct database access — a superuser, a DBA, a compromised dump. So this is deliberately called append-only and immutable, never tamper-evident.

A per-tenant hash chain is the documented next step: each record would carry the hash of the previous one, so altering or removing a record would break the chain and make tampering detectable even against privileged access. It is left out on purpose, because it has a real cost. Record N depends on record N−1, so the appends for a tenant must be serialized — a per-tenant advisory lock or a serializable transaction — which puts a serialization point on the decision hot path that today has none. The trade is tamper evidence in exchange for per-tenant write contention; the record already carries everything such a chain would need.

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
- Decisions: `POST http://localhost:5080/v1/decisions` with an `X-Tenant-Id` header

The connection string is under `ConnectionStrings:Verdict` in `src/Verdict.Api/appsettings.json` and can be overridden with the `ConnectionStrings__Verdict` environment variable. `docker compose` provisions the non-superuser `verdict_app` role through an init script, and the app connects as that role so row-level security applies.

## Testing

```
dotnet test
```

Unit tests cover pure domain primitives, the decision core, and the decision-to-record mapping. Integration tests start a throwaway PostgreSQL with Testcontainers, apply the migrations, round-trip a tenant, exercise `/health` end to end through the real host with `WebApplicationFactory`, prove tenant isolation adversarially, drive the decision endpoint (determinism across repeated calls, isolation when a single pooled connection is reused), and prove the audit guarantees against a real database — one record per decision, and `UPDATE`/`DELETE` rejected under the application role. They depend only on a running Docker daemon, not on `docker compose`.

## Database and migrations

Most modules own their EF Core migrations and a dedicated Postgres schema (`tenancy`, `access_model`). The AccessModel migration also enables row-level security and creates the per-table isolation policies in raw SQL. The `audit` schema is the exception: its table must be owned by a role other than the application's, so it is created by the database init script rather than an EF migration. A design-time factory lets the EF tools build a module's model without booting the host:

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
- Phase 2 — Decision engine (done): deterministic, explainable allow/deny behind `POST /v1/decisions`, default deny, a closed set of reason codes.
- Phase 3 — Decision audit (done): every decision persisted as an append-only record in the same unit of work, with `UPDATE`/`DELETE` blocked in the database. A per-tenant hash chain for tamper evidence is a documented next step, deliberately not built.
- Phase 4 — A fixed, typed set of ABAC conditions (no DSL) and revocation (current).
- Phase 5 — Test hardening and a written case study.

The publication point is around here: RBAC, deterministic explainable decisions, and an append-only audited log are real and proven. ABAC is an optional extension, not a requirement, and not a place to grow a policy language.
