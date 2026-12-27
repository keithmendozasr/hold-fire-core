# ADR-0004: Grading pipeline

- **Status:** Accepted
- **Date:** 2026-12-24
- **Deciders:** Keith Mendoza (product owner and code owner)
- **Related PRDs:** PRD-0001, PRD-0005

## Context

[PRD 0001](../prd/0001-product-vision.md#architecture-direction) lists the grading pipeline as a decision the product needs: the LLM provider boundary, prompt versioning, structured output, validation and retry, and how trainee text is fenced. [PRD 0005](../prd/0005-grading-and-results.md) is accepted and sets what grading must do. This ADR sets how.

The forces on it:

- **Grading must finish without the trainee.** Once an attempt is submitted it is graded even if the trainee closes the browser (0005 7.3), but [ADR 0002](0002-backend-language-framework-and-hosting.md) rules out relying on CPU between requests, because some hosts stop it.
- **An interrupted grading must be noticed later.** A restarted server has no memory of the call, so an interruption is worked out from stored timestamps (0005 10.4).
- **A fixed retry budget with complete records.** At most 2 retries, whatever the failure, with a 20-second limit on each call (0005 10.1), and token usage recorded for every call, failed ones included (0005 25.1).
- **The provider and model must be swappable** without changing grading logic (0005 MC.1), and the first build uses Claude Sonnet 5.6 (0005 MC.2).
- **Trainee text is untrusted and sensitive.** It must not be able to act as instructions (0005 PV.4), and must never reach logs (ADR 0002).
- **Everything runs on Docker Desktop** with a stub for the LLM (ADR 0002).

## Decision

**Where grading runs.** We will grade inside the submit request. The attempt is first saved as submitted and waiting for its grade, in one save; the grader is then called, and the response is sent when grading ends. The grading path ignores the client disconnecting. No database transaction or connection is held while waiting for the model. The trainee's own grading retry (0005 10.3) works the same way.

**Safety net.** The scheduled sweep job (`HoldFire.Sweep`) also looks for attempts still waiting 90 seconds after their grading started, and grades each once more. If that fails, or is itself interrupted, the attempt becomes "not graded". The longest a run can take is three 20-second calls plus 3 seconds of waiting between them, so a run that is still alive is never mistaken for an interrupted one.

**One run at a time.** Each grading run has its own ID, stored on the attempt under the same concurrency token as every other change. A run saves its result only if it is still the attempt's current run, so two runs can never both write, and two retries sent together start only one.

**Provider boundary.** Grading logic calls an interface owned by Hold Fire, `IGraderClient`. It takes a provider-neutral request (instructions, trusted scenario message, answer message, output schema) and returns the text, how the call ended, and the token usage. There are two implementations: one for the Claude API, and a stub that needs no network. The stub is accepted only in the Development environment, and the app does not start without a configured provider.

**Claude adapter.** We will use the official Anthropic C# SDK, with its own retries turned off so that our budget and usage records see every call. The model, effort level and output limit are configuration. We do not use the API's automatic fallback to another model after a refusal: a refusal has to be retried, logged and alerted on (0005 10.6), and the model ID stored with a grade must be the model that produced it.

**Structured output, checked twice.** The request carries a JSON schema that the provider enforces, with the covered and missed points placed before the score. Only a reply that ended normally is read, and our own validator then checks it again, because the provider cannot enforce every rule (such as at most 3 questions) and another provider may enforce none. The validator also applies the banned-phrase check (0005 9.2).

**Prompt layout.** A request has three parts, most stable first: the system instructions; a first user message with the trusted scenario material; and a second user message with the trainee's call and their fenced reasoning, or the "no decision" reason code. The first two are marked for the provider's prompt cache (0005 25.2). In the reasoning, `&`, `<` and `>` are escaped, so text that imitates a closing tag cannot end the fence.

**Prompt versions.** A prompt version is one database row holding the instructions for all three tasks (grading a call, "no decision" feedback, "no decision" questions), so a grade points at one version whichever task produced it. A unique index allows only one active version. Until the admin screens exist (0005 build order, step 2), versions and the banned-phrase list are hand-loaded from files in the repository.

**Logging.** Grading logs identifiers, outcomes and exception type names only. SDK exception messages can carry request content, so they are never logged. A refusal is logged under its own event ID, which the host's monitoring turns into the email alert.

## Consequences

- A submit request can stay open for a little over a minute in the worst case, so every proxy in front of the API needs a read timeout above that. The trainee's page must show a wait state, and must be able to fetch the result later if its connection drops.
- The sweep job changes from housekeeping for reports to part of grading: it has to run about every minute, and needs the grader's configuration and secret.
- An attempt whose grading was interrupted waits up to the 90 seconds plus the sweep's interval before it is graded.
- Any instance can be stopped at any time without losing a submitted attempt.
- The prompt text is public, because the repository is. Injection resistance has to come from fencing, validation and the injection test set, never from keeping the prompt secret.
- Claude Sonnet 5.6 always reasons before it answers, which costs time and output tokens. Whether the configured effort meets the 10-second target is settled by the calibration runs.
- Anthropic requires 30-day retention for some of its models. The provider's retention and training terms have to be confirmed for the chosen model before the beta (0001 Accounts and data).
- A new provider needs one adapter and a pass of the injection and calibration sets.

## Alternatives considered

- **An in-memory background queue.** The submit request would return at once, but the work would depend on CPU between requests, which ADR 0002 rules out, and a restart would lose the queue.
- **A message queue with a separate worker.** Survives restarts and frees the request, but adds a cloud service with an adapter per cloud and a second always-on process, for a volume that does not need it. The provider boundary and the run IDs would carry over if it is needed later.
- **Grading only in the scheduled job.** Simplest to reason about, but every trainee would wait for the next run, far past the 10-second target.
- **The page asking for grading in a second request.** A trainee who closes the browser between the two would always fall to the safety net.
- **A resilience library such as Polly for the retries.** The retry decision depends on validating the reply, and each try has to be stored with its outcome and usage. A three-step loop says that more plainly than a pipeline configured to do the same.
- **`Microsoft.Extensions.AI` as the boundary.** A general chat abstraction. Refusals, cache markers and schema-failure stops would still need provider-specific handling, so our own narrow interface is clearer.
- **Raw HTTP instead of the SDK.** Fewer dependencies, but we would maintain request, error and authentication handling that the SDK already covers.
- **Putting the scenario in the system prompt.** Works equally well with caching, but PRD 0001 keeps scenarios out of the system prompt.

## Dependencies and licensing

| Dependency | Used for | License |
| --- | --- | --- |
| Anthropic C# SDK (`Anthropic`) | Calling the Claude API | Apache-2.0 |

It is not copyleft. The exact version is pinned in `backend/Directory.Packages.props`.
