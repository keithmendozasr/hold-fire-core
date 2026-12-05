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

**Hosting.** We will ship the backend as an OCI container image and run it on a managed container service. The realistic equivalents are AWS ECS on Fargate (or App Runner), Google Cloud Run and Azure Container Apps, so the same image runs on all three. To keep that true:

- The image is built from Microsoft's .NET 10 ASP.NET runtime base image, using a chiseled (minimal, non-root) variant.
- Configuration comes from environment variables and the standard .NET configuration providers. Secrets are injected by the host, not read from a cloud's SDK.
- The container exposes liveness and readiness health endpoints and logs to standard output.
- Any cloud-specific service (storage, identity, email, the LLM provider) is reached only through an interface owned by Hold Fire, as the provider ADRs decide.

**Backend test tooling.**

- **NUnit 4** is the test framework for the unit, integration, security and backend E2E (LLM) layers, using its constraint-model assertions (`Assert.That`). No separate assertion library is added.
- **Fake clock:** `FakeTimeProvider` from `Microsoft.Extensions.TimeProvider.Testing`, paired with the `TimeProvider` used in production code.
- **Integration layer:** the API is hosted in-process with `Microsoft.AspNetCore.Mvc.Testing` (`WebApplicationFactory`) against a real PostgreSQL started with Testcontainers for .NET. The stub LLM and storage fakes are swapped in through dependency injection.
- **Fakes:** hand-written fakes behind Hold Fire's own interfaces. A mocking library is added only when a hand-written fake becomes unreasonable, and that addition gets its own review for license.

## Consequences

- One image runs on all three clouds. Moving clouds means changing the deployment configuration and the provider adapters, not the application.
- A container is always billed, or scales from zero with a cold start, depending on the host's settings. A cold start of a few seconds on the first request is acceptable for the beta. If it is not, minimum-instance settings fix it on all three hosts. Native AOT, which Minimal APIs support and controllers do not, remains an option for faster starts if any of our libraries come to support it.
- Integration tests need a container runtime (Docker or compatible) on developer machines and in CI.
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

## Dependencies and licensing

| Dependency | Used for | License |
| --- | --- | --- |
| .NET 10 runtime and SDK, ASP.NET Core | Runtime, web framework | MIT |
| Microsoft .NET container base images (chiseled) | Container runtime image | MIT for .NET; base OS packages under their own open-source licenses |
| Microsoft.Extensions.TimeProvider.Testing | Fake clock in tests | MIT |
| Microsoft.AspNetCore.Mvc.Testing | In-process API host for integration tests | MIT |
| NUnit 4, NUnit3TestAdapter | Test framework and runner | MIT |
| Testcontainers for .NET (PostgreSQL module) | Real database in integration tests | MIT |

None is copyleft. Exact versions are pinned in the project files when the projects are created, at the latest stable release, following the hang-back rule in CLAUDE.md. PostgreSQL and its .NET driver are chosen in [ADR 0001](0001-database-and-data-model.md), not here.
