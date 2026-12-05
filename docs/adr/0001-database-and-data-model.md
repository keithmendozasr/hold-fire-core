# ADR-0001: Database and data model

- **Status:** Accepted
- **Date:** 2026-12-05
- **Deciders:** Keith Mendoza (product owner and code owner)
- **Related PRDs:** PRD-0001, PRD-0002, PRD-0004 (also listed by PRD-0003, PRD-0006 and PRD-0007)

> Accepted for the database engine, version, connection, timestamps, logging, data access and migrations. How scenario versions and attempts are modeled is settled in code (the EF Core model and its migrations), not in an ADR. The other questions at the end of Context are still open and will be decided in new ADRs, since an accepted ADR is not revised.

## Context

[PRD 0001](../prd/0001-product-vision.md#architecture-direction) lists this as an ADR needed before building: the database and data model, including scenario versioning and attempt storage. The database is one of the boundaries 0001 requires to stay swappable, and the system must be able to run on AWS, Google Cloud or Azure without a rewrite.

[ADR 0002](0002-backend-language-framework-and-hosting.md) sets the backend this database serves, and leaves the choice of database and its .NET driver to this ADR. It already assumes PostgreSQL: the Docker Compose stack runs PostgreSQL, and integration tests start a real PostgreSQL with Testcontainers. The forces 0002 puts on the database:

- **Container hosting.** The API runs as one container image on AWS ECS on Fargate (or App Runner), Google Cloud Run or Azure Container Apps, and with `docker compose up` on a developer machine with no cloud account. The database must be reachable from all of them through a connection string supplied as configuration, with no cloud SDK in the app.
- **Time rules from stored timestamps.** Hosts may stop the CPU between requests, so the 5-minute inactivity abandon and the call window are worked out from stored timestamps whenever an attempt is read or written, and a separate scheduled sweep brings stored attempt states up to date for reports. Timestamps come from the server's `TimeProvider`.
- **No sensitive text in logs.** Reasoning text and "no decision" Other text must never reach logs, traces or metrics, including database-command logging.
- **C# on .NET 10.** Data access has to fit that stack.

Portability across clouds also rules out running a different database engine on each cloud behind an ORM (for example SQL Server on Azure and another engine on AWS). Nothing keeps two engines' data in sync, so a backup or failover copy has to be the same engine, using that engine's own replication or backup tools. Types, case sensitivity, transactions and locking also differ between engines, so the same code would behave differently on each, and every migration would need testing against each engine. One engine that all three clouds run as a managed service keeps the code identical everywhere.

Requirements from [PRD 0001](../prd/0001-product-vision.md#accounts-and-data):

- Each attempt stores user, scenario and scenario version, the scheduling it belongs to, whether it is a scheduled attempt or a replay, decision (Shoot, No Shoot, or "no decision" with its reason and any Other text), reasoning text (none for a "no decision"), display time used, score (null for a "no decision"), feedback or reflection questions, covered and missed points, model ID, prompt version, token usage, timestamps, grading status and run state (submitted, "no decision" submitted or abandoned).
- Reasoning text and "no decision" Other text are sensitive: kept in the cloud provider's default encrypted storage (no application-level encryption), with restricted internal access.
- The retention period for reasoning text is undecided; account deletion removes it.

Requirements from [PRD 0002](../prd/0002-accounts-and-admin-access.md):

- Account status with the states active, disabled, deletion requested and deleted (17.2, 14.1, T1).
- Deletion requests recorded without deleting anything (14.1), and a deletion that removes the account, reasoning text, "no decision" explanations, grade-dispute notes and attempt history while leaving other users' data untouched (14.3).
- A reasoning-text permission held per admin account (17.4).
- An audit log recording who, what, when and the record touched, that no API can edit or delete, and that never copies reasoning text (19.1 to 19.4).

Requirements from [PRD 0004](../prd/0004-scenario-run.md):

- Every attempt that reaches Ready ends in exactly one recorded state: submitted, "no decision" submitted, or abandoned. An attempt abandoned after Ready is stored as abandoned so the completion share can count it (6.2).
- The display time used, and when the image was shown, when it hid and when the call was made, stored with the attempt (2.1, 4.3).
- The attempt's last-activity time, so the 5-minute inactivity abandon can be worked out from stored data when the attempt is next read or written, or by the scheduled sweep (6.1, ADR 0002).
- The "no decision" explanation, stored with the attempt and kept apart from the reasoning text (4.2).
- The disclaimer acknowledgment, stored with the account (UF1.1).
- Attempts refer to a user only by account ID, so the dev-only sign-in used before PRD 0002 is built can be removed without touching stored attempts.

PRDs 0003, 0006 and 0007 also list this ADR; their inputs are still to be added here.

Questions left open by this ADR:

- How scenario versions and attempts are modeled (settled in code; see the status note).
- How the audit log is made append-only.
- How deletion is carried out completely, including backups.
- Whether deleted users' attempts stay in report aggregates as anonymous counts (open in PRD 0002).

## Decision

**Engine.** We will use standard community PostgreSQL, run as each cloud's managed service: Amazon RDS for PostgreSQL, Google Cloud SQL for PostgreSQL or Azure Database for PostgreSQL flexible server. We will not use the proprietary PostgreSQL-compatible variants (Amazon Aurora, Google AlloyDB), and we use only extensions that all three managed services offer. Locally and in CI, the official `postgres` container image runs the same major version.

**Version.** We will use PostgreSQL 18 at its latest minor release. PostgreSQL 19 was released on 2026-11-19 and is still at its X.0 release, and the managed services offer it only as a preview, so we hang back on it. We move to 19 once it has had its first patch releases and is generally available on all three managed services.

**Connection.** The app reads its connection string from configuration, injected by the host from its secret store like the other secrets in ADR 0002. The app uses password authentication over TLS. Cloud-specific identity-based database sign-in is not used, because it would need a cloud SDK in the app.

**Timestamps.** Every stored time is a `timestamptz` in UTC, taken from the server's `TimeProvider`.

**Logging.** Database-command logging never includes parameter values or row data: EF Core's sensitive-data logging stays off in every environment, so reasoning text and "no decision" Other text cannot reach logs through the database layer.

**Data access.** We will use Entity Framework Core 10 with the Npgsql provider (`Npgsql.EntityFrameworkCore.PostgreSQL`), and EF Core migrations for schema changes.

**Running migrations.** Migrations run as a separate step before a new version of the app takes traffic (an EF Core migration bundle run as the host's one-off or scheduled job, and as a service in the compose stack), not when the app starts. With several instances, or a host that scales from zero, migrations at startup can run twice at once or delay the first request.

## Consequences

- The same image runs against any of the three managed PostgreSQL services. Moving clouds means a dump and restore, or that engine's own replication, plus a new connection string, not a code change.
- Backup, restore and any later failover copy use PostgreSQL's own tools and each cloud's managed backups, all of the same engine.
- Integration tests run against the same PostgreSQL major version with Testcontainers, so every migration and query is tested against the real engine.
- Features only one cloud offers (Aurora's or AlloyDB's extensions, extensions missing on one service) are off the table, even when they would help.
- Because time rules read stored timestamps, the attempt's last-activity time has to be updated on every attempt read or write that counts as activity.
- The PostgreSQL major version is a planned upgrade, checked against all three managed services before it is moved.

## Alternatives considered

- **A different engine per cloud behind an ORM (for example SQL Server on Azure).** Rejected: no data sync between engines, behavior differs per engine, and every migration would need testing on each one. See Context.
- **Amazon Aurora PostgreSQL or Google AlloyDB.** PostgreSQL-compatible, but with proprietary features and no equivalent on the other clouds.
- **PostgreSQL 19.** Too new: still at 19.0 and only in preview on the managed services. See Decision.
- **Dapper with plain SQL migrations.** A lighter option than EF Core, with migrations not tied to any one framework. Not chosen because EF Core migrations are the workflow the code owner wants.
- **Running migrations at app startup.** Simplest, but risky with several instances or a cold start. See Decision.
- **Rust ORMs (SeaORM, SQLx, Diesel).** Considered while the backend language was open; no longer relevant since ADR 0002 chose C#.

## Dependencies and licensing

| Dependency | Used for | License |
| --- | --- | --- |
| PostgreSQL 18 | Database engine | PostgreSQL License |
| Official `postgres` container image | Local and CI database | PostgreSQL License for PostgreSQL; base OS packages under their own open-source licenses |
| Npgsql, Npgsql.EntityFrameworkCore.PostgreSQL | .NET driver and EF Core provider | PostgreSQL License |
| Entity Framework Core 10 (including migration tooling) | Data access and migrations | MIT |

None is copyleft. Exact versions are pinned when the projects are created, at the latest stable release, following the hang-back rule in CLAUDE.md.
