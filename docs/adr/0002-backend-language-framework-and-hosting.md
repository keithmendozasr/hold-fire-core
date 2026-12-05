# ADR-0002: Backend language, framework and hosting

- **Status:** Accepted
- **Date:** 2026-12-05
- **Deciders:** Keith Mendoza (product owner and code owner)
- **Related PRDs:** PRD-0001, PRD-0004, PRD-0005

## Context

[PRD 0001](../prd/0001-product-vision.md#architecture-direction) lists "Backend language, framework and hosting model" as an ADR the product needs. The decision is due now because the first build step, the scenario run ([PRD 0004](../prd/0004-scenario-run.md)) and grading ([PRD 0005](../prd/0005-grading-and-results.md)) slice, starts with the backend.

The forces on it:

- **Portable from day one.** The system must run on AWS, Google Cloud or Azure without a rewrite, and cloud-specific services are allowed only behind an interface with a realistic equivalent on the other two (0001 Architecture direction). 0001 names serverless functions as a place where this rule bites.
- **Low coupling.** No hard tie to one library, framework or provider where a thin boundary avoids it.
- **Server-authoritative timing.** The run's rules (the 5-second call with its 1-second tolerance, the 5-minute inactivity abandon, the image refused outside its window) are decided on the server with the server's clock (0004 4.3, 6.1, 3.1). The timing logic has to be testable with a fake clock (0004 T1).
- **Test layers.** 0001's Test plan defines unit, integration, component, backend E2E (LLM), frontend E2E and exploratory layers, and says tool choices belong in ADRs. This ADR picks the backend's tools. Frontend tools belong with the frontend decision.
- **Licensing.** The repo is source-available under BUSL-1.1, so every dependency's license must permit redistribution here (CLAUDE.md License).
- **Latest stable, but hang back on risky X.Y.0 releases** (CLAUDE.md Workflow rules).

## Decision

**Language and runtime.** We will write the backend in C# 14 on .NET 10. .NET 10 is the current long-term support (LTS) release, supported until November 2028. We stay on the LTS line rather than move to a newer standard-term release, because a short-lived runtime would force an upgrade in the middle of the beta for no product gain. We move to the next LTS release when it is out and has had its first patch releases.

**Framework and API style.** We will use ASP.NET Core with Minimal APIs, organized by feature: each feature (for example attempts, library) keeps its endpoint mappings, service and rules together. Endpoints return typed results (`Results<...>`) so every possible response is in the signature and in the generated OpenAPI document. Endpoints stay thin. Product rules such as the attempt state machine live in plain classes with no HTTP dependency, and they take time from `TimeProvider`, never from `DateTime.UtcNow`.

**Hosting.** We will ship the backend as an OCI container image and run it on a managed container service. The realistic equivalents are AWS ECS on Fargate (or App Runner), Google Cloud Run and Azure Container Apps, so the same image runs on all three. Which cloud hosts the first deployment is decided closer to deployment. To keep the image portable:

- The image is built from Microsoft's .NET 10 ASP.NET runtime base image, using the chiseled-extra variant: minimal and non-root like the plain chiseled image, but with the time zone data and ICU that UF3.3's US Eastern release dates (`America/New_York`) need.
- Configuration comes from environment variables and the standard .NET configuration providers. Secrets, including the Data Protection key ring (below), are injected by the host as configuration, not read through a cloud's SDK.
- The container exposes liveness and readiness health endpoints.
- Any cloud-specific service (storage, identity, email, secret store, the LLM provider) is reached only through an interface owned by Hold Fire, as the provider ADRs decide.

**Runs on Docker Desktop.** The whole service (the API, PostgreSQL with its migration step from [ADR 0001](0001-database-and-data-model.md), media storage, and stubs for the LLM and email) must run with `docker compose up` on a developer machine, with no cloud account. This is the working test of loose coupling: anything that only runs inside one cloud fails it. CI checks it by building the image and starting the compose stack.

**No reliance on background CPU.** Hosts that scale to zero may throttle or stop the CPU between requests. Time-based rules (the 5-minute inactivity abandon, the call window closing) are therefore worked out from stored timestamps whenever an attempt is read or written, never from an in-memory timer. Work that has to happen without a request, such as a sweep that brings stored attempt states up to date for reports, runs as a separate scheduled job, which every host and Docker Compose can run.

**Logging and observability.** Logs are structured JSON written to standard output. Traces and metrics use OpenTelemetry and are exported over OTLP, so any cloud's monitoring, or a local collector or dashboard in the compose stack, can receive them. Reasoning text and "no decision" Other text are sensitive ([0001 Accounts and data](../prd/0001-product-vision.md#accounts-and-data)) and must never be written to logs, traces or metrics, including request-body, exception and database-command logging. Request and response body logging stays off for the endpoints that carry that text.

**Data Protection keys.** ASP.NET Core signs and encrypts cookies with a key ring that by default lives in the container's filesystem, so a redeploy or a second instance would sign everyone out, which abandons their running attempts (0004 6.1). The key ring is kept in the cloud's secret store (Azure Key Vault, AWS Secrets Manager or Google Secret Manager) and the app only reads it:

- **Injected, read-only.** The host injects the key ring into the container from the secret store, as an environment variable. Locally and in the compose stack, the same environment variable is set directly. The app loads it through a Hold Fire-owned read-only key repository (an `IXmlRepository` implementation) with automatic key creation turned off, so the app holds no cloud SDK and no write access to the secret store, and runs the same code everywhere. Every instance uses the same Data Protection application name, so all instances read each other's cookies.
- **Rotated outside the app.** A scheduled rotation job (a small command-line tool in the same solution, run as the host's scheduled job) adds a new key to the stored ring with an activation date at least 2 days ahead, keeps the older keys so existing cookies still decrypt, and then triggers a rolling restart so running instances load the new ring before the key activates. Containers that start after the rotation, including every cold start from zero, get the new ring without a forced restart. A host that updates a mounted secret file in place may load the ring from that file instead, since Data Protection re-reads its key ring about once a day, but restarts are the method that works on every host.
- **Monitored, never fatal.** The app checks its key ring at startup and periodically. When the active key is close to expiry, or the app has fallen back to an expired key, it logs a warning, emits a metric and reports its health as degraded, not failed, so an alert shows that rotation is broken. The app never stops itself over a stale ring: a restart would load the same stale ring, and every instance would crash-loop over a problem that does not break sign-in.

**Backend test tooling.**

- **NUnit 4** is the test framework for the unit, integration, security and backend E2E (LLM) layers, using its constraint-model assertions (`Assert.That`). No separate assertion library is added.
- **Test runner:** Microsoft.Testing.Platform, through NUnit's runner support, with `dotnet test` set to use it. VSTest is not used.
- **Fake clock:** `FakeTimeProvider` from `Microsoft.Extensions.TimeProvider.Testing`, paired with the `TimeProvider` used in production code.
- **Integration layer:** the API is hosted in-process with `Microsoft.AspNetCore.Mvc.Testing` (`WebApplicationFactory`) against a real PostgreSQL started with Testcontainers for .NET. The stub LLM and storage fakes are swapped in through dependency injection.
- **Fakes:** hand-written fakes behind Hold Fire's own interfaces. A mocking library is added only when a hand-written fake becomes unreasonable, and that addition gets its own review for license.

## Consequences

- One image runs on all three clouds. Moving clouds means changing the deployment configuration and the provider adapters, not the application.
- A container is always billed, or scales from zero with a cold start, depending on the host's settings. A cold start of a few seconds on the first request is acceptable for the beta. If it is not, minimum-instance settings fix it on all three hosts. Native AOT, which Minimal APIs support and controllers do not, remains an option for faster starts if any of our libraries come to support it.
- Integration tests and the compose stack need a container runtime on developer machines and in CI. Docker Desktop is free for personal use and small businesses; Podman or Rancher Desktop are alternatives if that changes.
- Every new provider adapter needs a local stand-in (a container, a file-based implementation or a stub) before it can merge, or the Docker Desktop test fails.
- Because time-based rules are evaluated on read and write, a stored attempt can show an out-of-date state until it is next touched or the scheduled sweep runs. Reports must either run after the sweep or apply the same rules when they read.
- Key rotation is Hold Fire's job, not the framework's: the rotation job has to run reliably, and an alert on the key-ring health metric has to exist before the first deployment. The rotation job, not the app, needs write access to the key-ring secret, through each cloud's CLI or a small adapter in the job.
- Keeping sensitive text out of logs is an ongoing obligation: new logging, tracing or error handling around attempt endpoints must be checked against it.
- Because timing rules read from `TimeProvider`, the server's clock is the only clock the rules see, and the unit tests can drive every timeout exactly.
- Developers who know only controller-based ASP.NET face a small learning curve. The feature-folder layout keeps endpoints easy to find.
- Upgrading .NET is a planned piece of work at each LTS release, not a continuous one.

## Alternatives considered

- **Rust with Axum on AWS Lambda.** Raised in 0001 as a possibility. Lambda ties deployment to one cloud's functions service, which conflicts with the portability rule. Rust would also be slower for the code owner to build and maintain in than C#.
- **Each cloud's functions service (Lambda, Cloud Functions, Azure Functions).** Each has its own triggers, packaging and runtime limits, so portability would need three deployment shapes or a lowest-common-denominator layer. Containers give one shape that all three clouds run.
- **A newer standard-term .NET release.** Supported for a shorter time than .NET 10. See Decision.
- **ASP.NET Core MVC controllers.** Fully supported, but more ceremony per endpoint, no Native AOT, and new ASP.NET Core features land for Minimal APIs first. Nothing in Hold Fire's API needs MVC conventions.
- **xUnit v3.** A fine choice, with no feature Hold Fire needs that NUnit lacks. The code owner prefers NUnit.
- **FluentAssertions.** Version 8 moved to a commercial license, which is not acceptable here. NUnit's own assertions are enough.
- **Moq.** Not chosen because of its SponsorLink history. Hand-written fakes fit 0001's "fakes for the clock, the LLM client and storage".
- **VSTest.** The older test runner. Microsoft.Testing.Platform is its replacement, runs tests as plain executables and is supported by `dotnet test` in .NET 10.
- **The plain chiseled image.** Smaller, but it lacks time zone data and ICU, so `America/New_York` lookups would fail.
- **Data Protection keys in the database or blob storage.** Both are supported by ASP.NET Core, but the code owner wants keys in a secret store, where access is narrower and audited.
- **The app rotating its own keys in the secret store.** Rotation would be automatic, but the web app would need write access and a key-writing adapter with a cloud SDK for each cloud. The ready-made packages store the ring in blob storage or Parameter Store rather than the secret store, so these would be custom code that has to handle concurrent writes from several instances.
- **In-memory timers for timeouts.** Lost on restart and silent when the host stops the CPU between requests.

## Dependencies and licensing

| Dependency | Used for | License |
| --- | --- | --- |
| .NET 10 runtime and SDK, ASP.NET Core | Runtime, web framework | MIT |
| Microsoft .NET container base images (chiseled-extra) | Container runtime image | MIT for .NET; base OS packages under their own open-source licenses |
| OpenTelemetry .NET (hosting extensions, ASP.NET Core instrumentation, OTLP exporter) | Traces and metrics | Apache-2.0 |
| Microsoft.Testing.Platform | Test runner | MIT |
| Microsoft.Extensions.TimeProvider.Testing | Fake clock in tests | MIT |
| Microsoft.AspNetCore.Mvc.Testing | In-process API host for integration tests | MIT |
| NUnit 4, NUnit3TestAdapter | Test framework and runner | MIT |
| Testcontainers for .NET (PostgreSQL module) | Real database in integration tests | MIT |

None is copyleft. Exact versions are pinned in the project files when the projects are created, at the latest stable release, following the hang-back rule in CLAUDE.md. PostgreSQL and its .NET driver are chosen in [ADR 0001](0001-database-and-data-model.md), not here.
