# ADR-0001: Database and data model

- **Status:** Draft
- **Date:** 2026-11-28
- **Deciders:** Product owner, code owners
- **Related PRDs:** PRD-0001, PRD-0002 (also listed by PRD-0003, PRD-0004, PRD-0006 and PRD-0007)

> Placeholder. This ADR is not decided yet. It records the questions the decision has to answer and the requirements that feed it, so PRDs can link to it. Fill in Decision, Consequences, Alternatives considered and Dependencies and licensing when the decision is made.

## Context

[PRD 0001](../prd/0001-product-vision.md#architecture-direction) lists this as an ADR needed before building: the database and data model, including scenario versioning and attempt storage. The database is one of the boundaries 0001 requires to stay swappable, and the system must be able to run on AWS, Google Cloud or Azure without a rewrite.

Requirements from [PRD 0001](../prd/0001-product-vision.md#accounts-and-data):

- Each attempt stores user, scenario and scenario version, decision, reasoning text, score, feedback, covered and missed points, model ID, prompt version, token usage, timestamps and grading status.
- Reasoning text is sensitive: encrypted at rest and with restricted internal access.
- The retention period for reasoning text is undecided; account deletion removes it.

Requirements from [PRD 0002](../prd/0002-accounts-and-admin-access.md):

- Account status with the states active, disabled, deletion requested and deleted (17.2, 14.1, T1).
- Deletion requests recorded without deleting anything (14.1), and a deletion that removes the account, reasoning text, "no decision" explanations, grade-dispute notes and attempt history while leaving other users' data untouched (14.3).
- A reasoning-text permission held per admin account (17.4).
- An audit log recording who, what, when and the record touched, that no API can edit or delete, and that never copies reasoning text (19.1 to 19.4).

PRDs 0003, 0004, 0006 and 0007 also list this ADR; their inputs are still to be added here.

Questions this ADR must answer:

- Which kind of database, and how it stays portable across the three clouds.
- How scenario versions and attempts are modeled.
- How reasoning text is encrypted at rest, and who holds the keys.
- How the audit log is made append-only.
- How deletion is carried out completely, including backups.
- Whether deleted users' attempts stay in report aggregates as anonymous counts (open in PRD 0002).

## Decision

Not decided yet.

## Consequences

To be written with the decision.

## Alternatives considered

To be listed.

## Dependencies and licensing

To be listed with the decision.
