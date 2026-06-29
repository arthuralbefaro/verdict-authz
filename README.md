# Verdict

A multi-tenant authorization service that answers one question — *can this subject perform this action on this resource, in this tenant?* — with a deterministic, explainable decision, and records every decision in an append-only audit log that the database itself keeps immutable.

Verdict is a Policy Decision Point (PDP): callers ask, it decides and remembers. It does not authenticate anyone — identities arrive already resolved. That boundary is deliberate, and it's what keeps the project focused on the parts of authorization that are actually hard.

## What it demonstrates

Authorization looks like a lookup table until you take the guarantees seriously:

- A decision must be the same every time for the same input — no hidden nondeterminism, and a stable reason attached to every allow and deny.
- Tenant A must never see, touch, or be influenced by tenant B — and that has to hold for reads, writes, raw SQL, and revocation, not just the happy path.
- Every decision must be auditable after the fact, and the audit record must survive even the application that wrote it.

Each of these is enforced and proven by an integration test against a real PostgreSQL instance, not asserted in prose.

## The flow, end to end

Provision roles and permissions per tenant → ask `POST /v1/decisions` → get back `{ allowed, reason, decisionId }`, deterministic and explainable → the decision is written, in the same transaction, as exactly one immutable audit record → revoke an assignment, and the next decision reflects it.

## What this is, and isn't

This is a study project. I built it to go deep on authorization, multi-tenant isolation, and database-enforced guarantees — the same way [Courier](https://github.com/arthuralbefaro/courier) went deep on webhook delivery. It is not a product.

Deliberately out of scope, each a documented decision rather than a gap:

- no authentication, OAuth, or token issuance — Verdict is the PDP, not the PEP;
- no attribute-based conditions (ABAC) yet — documented as the next step;
- no cryptographic hash chain on the audit log — the log is append-only and immutable in the database, and the tamper-evidence trade-off is written down honestly rather than overclaimed.

Knowing where to stop was part of the work.

---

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

The endpoint is `POST /v1/decisions`. The tenant comes only from the `X-Tenant-Id` header (a missing or invalid tenant is a 400, never an allow); the body carries `subject`, `action`, `resourceType`, and an optional `resourceId` reserved for the optional ABAC extension and unused in the decision today. The response is `{ allowed, reason, decisionId, decidedAt }` — the same shape that is persisted as the audit record.

## Audit log

Every decision is written to an append-only log in the same unit of work that produces it: the decision is only emitted if its record commits, so "one decision, exactly one record" is an invariant rather than an intention. The record holds what the decision was — tenant, subject, action, resource type, allowed, reason, decision id, and timestamp — the same shape the endpoint returns.

Immutability is enforced in the database, not trusted to the application. The audit table is owned by a privileged bootstrap role; the application connects as `verdict_app`, which is granted only `INSERT` and `SELECT`, and a `BEFORE UPDATE OR DELETE` trigger raises on any mutation. Because `verdict_app` does not own the table, it cannot drop the trigger or grant itself more — the application role is genuinely held to append-only. The same row-level security as the other modules keeps one tenant's records invisible to another.

What this gives you: a tenant cannot modify or delete its audit history through the application or its database role. What it does not give you: detection of tampering by a principal with privileged, direct database access — a superuser, a DBA, a compromised dump. So this is deliberately called append-only and immutable, never tamper-evident.

A per-tenant hash chain is the documented next step: each record would carry the hash of the previous one, so altering or removing a record would break the chain and make tampering detectable even against privileged access. It is left out on purpose, because it has a real cost. Record N depends on record N−1, so the appends for a tenant must be serialized — a per-tenant advisory lock or a serializable transaction — which puts a serialization point on the decision hot path that today has none. The trade is tamper evidence in exchange for per-tenant write contention; the record already carries everything such a chain would need.

## Revocation

Revoking a subject's role is a tenant-scoped write, not a privileged shortcut: `DELETE /v1/subjects/{subjectId}/roles/{roleId}` removes the assignment as `verdict_app`, under the same `X-Tenant-Id` and row-level security as everything else. A tenant cannot revoke another tenant's assignment — its `DELETE` simply matches no rows — and the integration tests prove that through raw SQL as well as the endpoint.

It is idempotent: revoking an assignment that does not exist, or one that belongs to another tenant and is invisible, returns `204 No Content`, because the postcondition is the same either way and a security operation should be safe to retry.

Because the engine reads the subject's access from the database on every call, with nothing cached, a revocation takes effect on the very next decision. The lifecycle test runs the whole loop against a real database: a request is allowed, the granting assignment is revoked, the same request is then denied with `DeniedNoAssignment`, and the audit log holds both decisions as two distinct immutable records — the access change is visible over time, which is the point of auditing it.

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
- Revocation: `DELETE http://localhost:5080/v1/subjects/{subjectId}/roles/{roleId}` with an `X-Tenant-Id` header

The connection string is under `ConnectionStrings:Verdict` in `src/Verdict.Api/appsettings.json` and can be overridden with the `ConnectionStrings__Verdict` environment variable. `docker compose` provisions the non-superuser `verdict_app` role through an init script, and the app connects as that role so row-level security applies.

## Testing

```
dotnet test
```

Unit tests cover pure domain primitives, the decision core, and the decision-to-record mapping. Integration tests start a throwaway PostgreSQL with Testcontainers, apply the migrations, round-trip a tenant, exercise `/health` end to end through the real host with `WebApplicationFactory`, prove tenant isolation adversarially, drive the decision endpoint (determinism across repeated calls, isolation when a single pooled connection is reused), prove the audit guarantees against a real database (one record per decision, `UPDATE`/`DELETE` rejected under the application role), and run the revocation lifecycle (allow, revoke, deny on the next call, with both decisions audited) including its cross-tenant isolation. They depend only on a running Docker daemon, not on `docker compose`.

## Database and migrations

Most modules own their EF Core migrations and a dedicated Postgres schema (`tenancy`, `access_model`). The AccessModel migration also enables row-level security and creates the per-table isolation policies in raw SQL. The `audit` schema is the exception: its table must be owned by a role other than the application's, so it is created by the database init script rather than an EF migration. A design-time factory lets the EF tools build a module's model without booting the host:

```
dotnet tool restore
dotnet ef migrations add <Name> \
  --project src/Verdict.Modules.Tenancy \
  --startup-project src/Verdict.Modules.Tenancy \
  --output-dir Persistence/Migrations
```

## Scope and non-goals

In access-control terms, Verdict is a PDP — a policy decision point. A caller (a PEP, the point that actually intercepts and enforces requests) presents subject, action, resource, and tenant; Verdict returns an explainable allow or deny and records it. Building a PEP is out of scope by design.

Three things are deliberately absent, each a decision rather than a gap:

- No ABAC. Decisions are pure RBAC today. A fixed, typed set of attribute conditions — read from request attributes, with no DSL and no policy language — is the optional next step; the `resourceId` already carried on a request is the seam for it.
- No hash chain. The audit log is append-only and immutable, not tamper-evident. Making it tamper-evident against privileged access is a documented next step with a real cost (see [Audit log](#audit-log)).
- No authentication. There is no login, token issuance, or user management. A subject arrives already resolved from outside; Verdict is the decision point, not the identity provider.

## Roadmap

Built in phases. Phase 4 is the intended publication point: the RBAC lifecycle and an append-only audited log are real and proven.

- Phase 0 — Foundation (done): modular skeleton, Postgres and the first migration, health and OpenAPI, a Testcontainers integration test, CI.
- Phase 1 — Tenancy and RBAC domain (done): roles, permissions, and assignments, with tenant isolation enforced in depth and backstopped by Postgres row-level security.
- Phase 2 — Decision engine (done): deterministic, explainable allow/deny behind `POST /v1/decisions`, default deny, a closed set of reason codes.
- Phase 3 — Decision audit (done): every decision persisted as an append-only record in the same unit of work, with `UPDATE`/`DELETE` blocked in the database. A per-tenant hash chain for tamper evidence is a documented next step, deliberately not built.
- Phase 4 — Revocation (done): removing an assignment, tenant-scoped and enforced by row-level security, takes effect on the next decision.
- Phase 5 — ABAC (optional): a fixed, typed set of attribute conditions evaluated from request attributes, with no DSL and no policy language. A documented extension, not a requirement.
