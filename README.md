# Verdict

[![CI](https://github.com/arthuralbefaro/verdict-authz/actions/workflows/ci.yml/badge.svg)](https://github.com/arthuralbefaro/verdict-authz/actions)
[![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

Verdict is a multi-tenant authorization service. It answers one question: can this subject perform this action on this resource, in this tenant? The answer is deterministic, it carries a reason, and it is recorded in an append-only audit log that the database itself keeps immutable.

Verdict is a Policy Decision Point. Callers ask, it decides and remembers. It does not authenticate anyone, because identities arrive already resolved. That boundary is deliberate and it keeps the project on the parts of authorization that are actually hard.

This is a study project, not a product. I built it to go deep on authorization, multi-tenant isolation, and guarantees enforced by the database, the same way [Courier](https://github.com/arthuralbefaro/courier) went deep on webhook delivery.

## Quick start

You need the .NET 10 SDK and Docker.

```bash
docker compose up -d
dotnet run --project src/Verdict.Api
```

In Development the host applies migrations on startup. `docker compose` provisions the non-superuser `verdict_app` role through an init script, and the app connects as that role so row-level security applies.

Once it is running:

| | |
| --- | --- |
| API reference (Scalar) | <http://localhost:5080/scalar> |
| OpenAPI document | <http://localhost:5080/openapi/v1.json> |
| Health | <http://localhost:5080/health>, `/health/live`, `/health/ready` |

The connection string lives under `ConnectionStrings:Verdict` in `src/Verdict.Api/appsettings.json`. Override it with the `ConnectionStrings__Verdict` environment variable.

## Asking for a decision

The tenant comes only from the `X-Tenant-Id` header. A missing or invalid tenant is a 400, never an allow.

```bash
curl -X POST http://localhost:5080/v1/decisions \
  -H "X-Tenant-Id: <tenant>" \
  -H "Content-Type: application/json" \
  -d '{ "subject": "user-42", "action": "read", "resourceType": "invoice" }'
```

```json
{
  "allowed": true,
  "reason": "AllowedByRole",
  "decisionId": "...",
  "decidedAt": "..."
}
```

The body also accepts an optional `resourceId`, reserved for the ABAC extension and unused in the decision today. The response shape is the same one persisted as the audit record.

Revoking an assignment uses the same header and the same isolation rules:

```bash
curl -X DELETE http://localhost:5080/v1/subjects/{subjectId}/roles/{roleId} \
  -H "X-Tenant-Id: <tenant>"
```

## What it guarantees

Authorization looks like a lookup table until you take the guarantees seriously.

1. A decision is the same every time for the same input, with no hidden nondeterminism and a stable reason on every allow and deny.
2. Tenant A never sees, touches, or influences tenant B. That holds for reads, writes, raw SQL, and revocation, not only for the happy path.
3. Every decision is auditable after the fact, and the audit record survives the application that wrote it.

Each of these is enforced and proven by an integration test against a real PostgreSQL instance rather than asserted in prose.

## Architecture

Verdict is a modular monolith: one deployable, composed of independent modules with enforced boundaries. Not microservices, and not just folders.

```mermaid
flowchart TD
    API["<b>Verdict.Api</b><br/>host · endpoints · health<br/><i>the only composition root</i>"]

    API --> T["Tenancy"]
    API --> AM["AccessModel"]
    API --> D["Decision"]
    API --> AU["Audit"]

    T --> SK["<b>Verdict.SharedKernel</b><br/>identifiers · Result · contracts"]
    AM --> SK
    D --> SK
    AU --> SK

    style API fill:#512BD4,stroke:#512BD4,color:#fff
    style SK fill:#2d333b,stroke:#444c56,color:#fff
```

What makes it modular rather than merely organized: each module is its own class library, exposes one small composition seam (`AddXxxModule`), and keeps everything else `internal`. The host is the only caller. Modules never reach into each other's internals and communicate only through public contracts in the shared kernel.

The readiness check shows the seam at work. It aggregates the `IReadinessProbe` implementations that modules expose, so the host can report that the Tenancy database is reachable without ever seeing that module's `DbContext`.

EF Core owns the configuration and management data. The audit log's immutability is built on raw SQL and Postgres ownership instead of EF, and that split is deliberate.

```
src/
  Verdict.Api                  ASP.NET Core host and composition root
  Verdict.SharedKernel         TenantId, SubjectId, Result, ITenantContext, IReadinessProbe
  Verdict.Modules.Tenancy      Tenant, DbContext, migration
  Verdict.Modules.AccessModel  roles, permissions, assignments; tenant isolation
  Verdict.Modules.Decision     deterministic, explainable decision engine
  Verdict.Modules.Audit        append-only, immutable decision audit log
tests/
  Verdict.UnitTests
  Verdict.IntegrationTests     Testcontainers against a real Postgres
```

## Access model and tenant isolation

The AccessModel module holds a small RBAC model: roles, permissions, role-permission links, and subject-to-role assignments, all scoped by tenant. A subject is just an external identifier inside a tenant, so there is no user management here. The module exposes one public contract, `ISubjectAccessReader`, which the decision engine consumes.

Isolation is enforced in depth, and the strongest layer lives in the database:

- A request carries its tenant in `X-Tenant-Id`, and middleware resolves it into a scoped `ITenantContext`. With no tenant in context, tenant-owned data reads back empty and writes are refused. It fails closed.
- A global query filter scopes every read to the current tenant.
- A `SaveChanges` interceptor stamps the tenant on inserts and rejects any write whose tenant does not match the context, covering the half a read filter cannot.
- PostgreSQL row-level security is the backstop. Every AccessModel table runs `FORCE ROW LEVEL SECURITY` with a policy keyed off a per-connection setting (`verdict.tenant_id`) that is set on each connection open. Isolation therefore holds even for raw SQL or an EF query with its filters ignored.

Row-level security only bites when the application connects as a non-superuser role. Superusers and `BYPASSRLS` roles skip it, and `FORCE` is what makes it apply to the table owner. So the app connects as a dedicated non-superuser role, `verdict_app`, provisioned by a database init script and used by both migrations and runtime. The integration tests prove this adversarially: one tenant trying to read another's rows through raw SQL or `IgnoreQueryFilters`, or to write across tenants, all fail.

## Decision engine

The Decision module answers `(subject, action, resourceType)` within a tenant with an allow or a deny plus a reason. Two properties matter more than the answer itself, and the tests exist to hold them.

**Determinism.** The evaluation core is a pure function of the request and the subject's access. No clock, identity, or randomness reaches the judgment. Those live only in the response envelope (`decisionId`, `decidedAt`). Queries that feed a decision are explicitly ordered, and the core works over a set, so iteration order cannot change the outcome.

**Explainability.** Every decision, allow or deny, carries a reason from a closed enum:

| Reason | Meaning |
| --- | --- |
| `AllowedByRole` | A role assigned to the subject grants the requested permission. |
| `DeniedNoAssignment` | The subject has no role assignment in the tenant. |
| `DeniedNoMatchingPermission` | The subject is assigned roles, but none grant the request. |

The precedence is total. A matching permission allows; otherwise the absence of any assignment is reported before the absence of a matching permission. Default deny is the fallthrough, so anything not explicitly allowed is denied.

## Audit log

Every decision is written to an append-only log in the same unit of work that produces it. The decision is only emitted if its record commits, which makes "one decision, exactly one record" an invariant rather than an intention. The record holds the tenant, subject, action, resource type, allowed, reason, decision id, and timestamp, the same shape the endpoint returns.

Immutability is enforced in the database, not trusted to the application. A privileged bootstrap role owns the audit table. The application connects as `verdict_app`, which is granted only `INSERT` and `SELECT`, and a `BEFORE UPDATE OR DELETE` trigger raises on any mutation. Because `verdict_app` does not own the table, it cannot drop the trigger or grant itself more, so the application role is genuinely held to append-only. The same row-level security as the other modules keeps one tenant's records invisible to another.

What this gives you: a tenant cannot modify or delete its audit history through the application or its database role. What it does not give you: detection of tampering by a principal with privileged, direct database access, such as a superuser, a DBA, or a compromised dump. So this is deliberately called append-only and immutable, never tamper-evident.

A per-tenant hash chain is the documented next step. Each record would carry the hash of the previous one, so altering or removing a record would break the chain and make tampering detectable even against privileged access. It is left out on purpose, because it has a real cost. Record N depends on record N-1, so the appends for a tenant have to be serialized, either with a per-tenant advisory lock or a serializable transaction. That puts a serialization point on a decision hot path that today has none. The trade is tamper evidence in exchange for per-tenant write contention. The record already carries everything such a chain would need.

## Revocation

Revoking a subject's role is a tenant-scoped write, not a privileged shortcut. `DELETE /v1/subjects/{subjectId}/roles/{roleId}` removes the assignment as `verdict_app`, under the same `X-Tenant-Id` and row-level security as everything else. A tenant cannot revoke another tenant's assignment, because its `DELETE` simply matches no rows, and the integration tests prove that through raw SQL as well as the endpoint.

It is idempotent. Revoking an assignment that does not exist, or one that belongs to another tenant and is invisible, returns `204 No Content`, because the postcondition is the same either way and a security operation should be safe to retry.

The engine reads the subject's access from the database on every call with nothing cached, so a revocation takes effect on the very next decision. The lifecycle test runs the whole loop against a real database: a request is allowed, the granting assignment is revoked, the same request is then denied with `DeniedNoAssignment`, and the audit log holds both decisions as two distinct immutable records. The access change is visible over time, which is the point of auditing it.

## Testing

```bash
dotnet test
```

Unit tests cover the pure domain primitives, the decision core, and the decision-to-record mapping.

Integration tests start a throwaway PostgreSQL with Testcontainers, apply the migrations, and then: round-trip a tenant, exercise `/health` end to end through the real host with `WebApplicationFactory`, prove tenant isolation adversarially, drive the decision endpoint for determinism across repeated calls and for isolation when a single pooled connection is reused, prove the audit guarantees against a real database (one record per decision, `UPDATE` and `DELETE` rejected under the application role), and run the revocation lifecycle including its cross-tenant isolation. They depend only on a running Docker daemon, not on `docker compose`.

## Database and migrations

Most modules own their EF Core migrations and a dedicated Postgres schema (`tenancy`, `access_model`). The AccessModel migration also enables row-level security and creates the per-table isolation policies in raw SQL.

The `audit` schema is the exception. Its table has to be owned by a role other than the application's, so the database init script creates it instead of an EF migration.

A design-time factory lets the EF tools build a module's model without booting the host:

```bash
dotnet tool restore
dotnet ef migrations add <Name> \
  --project src/Verdict.Modules.Tenancy \
  --startup-project src/Verdict.Modules.Tenancy \
  --output-dir Persistence/Migrations
```

## Scope and non-goals

In access-control terms, Verdict is a PDP, a policy decision point. A caller (a PEP, the point that actually intercepts and enforces requests) presents subject, action, resource, and tenant, and Verdict returns an explainable allow or deny and records it. Building a PEP is out of scope by design.

Three things are deliberately absent, each a decision rather than a gap:

- **No ABAC.** Decisions are pure RBAC today. A fixed, typed set of attribute conditions, read from request attributes with no DSL and no policy language, is the optional next step. The `resourceId` already carried on a request is the seam for it.
- **No hash chain.** The audit log is append-only and immutable, not tamper-evident. Making it tamper-evident against privileged access is a documented next step with a real cost, described above.
- **No authentication.** There is no login, token issuance, or user management. A subject arrives already resolved from outside. Verdict is the decision point, not the identity provider.

## Roadmap

Built in phases. Phase 4 was the intended publication point: the RBAC lifecycle and an append-only audited log are real and proven.

- **Phase 0, foundation** (done). Modular skeleton, Postgres and the first migration, health and OpenAPI, a Testcontainers integration test, CI.
- **Phase 1, tenancy and RBAC domain** (done). Roles, permissions, and assignments, with tenant isolation enforced in depth and backstopped by Postgres row-level security.
- **Phase 2, decision engine** (done). Deterministic, explainable allow and deny behind `POST /v1/decisions`, default deny, a closed set of reason codes.
- **Phase 3, decision audit** (done). Every decision persisted as an append-only record in the same unit of work, with `UPDATE` and `DELETE` blocked in the database.
- **Phase 4, revocation** (done). Removing an assignment, tenant-scoped and enforced by row-level security, takes effect on the next decision.
- **Phase 5, ABAC** (optional). A fixed, typed set of attribute conditions evaluated from request attributes, with no DSL and no policy language. A documented extension, not a requirement.

## License

[MIT](LICENSE).
