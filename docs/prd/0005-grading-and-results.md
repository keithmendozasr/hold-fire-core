# PRD-0005: Grading and results

| Field | Value |
| --- | --- |
| Version | 0.3 |
| Date | 2026-12-24 |
| Author | Claude, requested by the product owner |
| Owner | Product owner |
| Status | Draft |
| Related ADRs | [0001](../adr/0001-database-and-data-model.md) (database and data model), [0002](../adr/0002-backend-language-framework-and-hosting.md) (backend and hosting); Grading pipeline is still to come |

This feature PRD refines [PRD 0001](0001-product-vision.md) requirements 7 to 10, 23 and 25 and the [Grading design](0001-product-vision.md#grading-design), including its [No-decision feedback](0001-product-vision.md#no-decision-feedback). Where the two disagree, 0001 takes precedence. It does not restate the grading design; it turns it into requirements. Detail requirements keep 0001's numbers (7.1 is the first detail of requirement 7); details of no-decision feedback, prompt design and model choice, which 0001 does not number, are ND.1, PV.1, MC.1 and so on. Anything 0001 does not state is marked **(proposal)** until the owner accepts it. Build order: (1) Scenario run ([0004](0004-scenario-run.md)) and Grading and results ([0005](0005-grading-and-results.md)) are built first, together, as a thin vertical slice; (2) Accounts and admin access ([0002](0002-accounts-and-admin-access.md)), with 0005's prompt-version screens on its admin console; (3) Scenario authoring ([0003](0003-scenario-authoring.md)), including test-grade; (4) History and grade disputes ([0006](0006-history-and-grade-disputes.md)) and Reporting ([0007](0007-reporting.md)). This PRD is step 1, built with 0004, on the throwaway scaffolding described in 0004. In the slice the first prompt version and the banned phrase list (9.2) are hand-loaded, the prompt version is active, and the injection test set still has to pass against it (T3). The calibration set is not needed to finish the slice; it must be in place, and the model chosen from it, before the beta (MC.2). The admin console screens for editing, validating and activating prompt versions (PV.1 to PV.3), and for editing the banned phrase list, are built in step 2, on 0002's admin console shell.

## Summary

The grader call for each submitted attempt that has a call, what a "no decision" gets back, validation and retry, "not graded" attempts, the wrong-call rule, the result screen, versioned grading prompts that are activated only after they pass validation, the model choice, and the latency and cost-per-grade records behind 0001's targets.

## Problem

The score and feedback are the product. They have to be consistent from run to run, resistant to a trainee trying to talk the grader into a 5, free of legal conclusions, and cheap and fast enough for a subscription price. The prompt has to be tunable without a release, but a careless prompt edit must not be able to change live grading.

## Goals

- Every attempt submitted with a call ends graded, with a validated score and feedback, or "not graded" with a way to retry, unless the trainee leaves while it is being graded (10.4).
- Every "no decision" gets the response its reason calls for, and never a score.
- A prompt edit reaches live grading only after it passes the calibration set and the injection tests on the server.
- Every graded attempt records its prompt version, model ID, grading time and token usage.
- The model is chosen from calibration results and cost per grade, not from impressions.

## Non-goals

- History, flags and flag review, which are in [0006](0006-history-and-grade-disputes.md).
- Regrading an attempt that already has a grade. A trainee who disagrees with a grade sends feedback instead (10.6).
- Reports, including how cost per grade is displayed, which are in [0007](0007-reporting.md). This PRD records the data.
- Grading of video or multi-image scenarios.

## Users and scenarios

- **Trainee.** Submits an attempt, sees a short wait state, then the result: score, feedback, the image again and the disclaimer. If grading fails, is told so and can retry grading later without redoing the scenario.
- **Trainee who made no decision.** Picks a reason, then sees feedback, questions to think about, or a note that no call was made, depending on the reason. Never sees a score.
- **Admin.** Edits the grading prompt as a draft version, starts a validation run (calibration set and injection tests) from the admin console, reads the results, and activates the version if it passed, or rolls back to an earlier one. Gets an email alert when the model refuses to grade an attempt, and investigates.

## Requirements

**Grader call and result (0001 req 7)**

- 7.1 Each attempt submitted with a call is graded with the inputs set out in [0001 Grading design](0001-product-vision.md#inputs-and-output), for the scenario version the trainee ran. This is one grader call, plus any retries under 10.1. A "no decision" follows ND.1 to ND.5 instead.
- 7.2 The output must be schema-enforced structured output with the fields in 0001 (`score`, `points_covered`, `points_missed`, `feedback`).
- 7.3 The trainee sees a wait state while grading runs.
- 7.4 For an attempt with a call, the result screen shows the score, the feedback, the image again for review, and the disclaimer. `points_covered` and `points_missed` are stored but not shown.

**Wrong call (0001 req 8)**

- 8.1 The call is checked against the scenario's correct decision in code. On a wrong call, the grader is still asked for feedback, its score is ignored, and the attempt is recorded with 0.

**No decision (0001 No-decision feedback, [0004](0004-scenario-run.md) 4.2)**

- ND.1 A "no decision" is never scored. Its score is stored as null, not 0, so it is not a wrong call and does not enter the average score.
- ND.2 What the trainee sees depends on the reason, always with the disclaimer and never with a score:
    - Scene reading, cue interpretation, hesitation and Other: one grader call returns feedback on the decisive cues in the scene and what to look for next time.
    - Fear of error: one grader call returns 1 to 3 questions for the trainee to think about. They point at the decisive cues without saying what to conclude from them, and never state or hint at the correct decision.
    - Pace and distraction, including distraction recorded by the server because the trainee left at the reason picker: no grader call. The result says that no call was made.
- ND.3 The grader receives the scenario context, the image description, the expected answer and the reason as a fixed code. The Other text is never sent, so no trainee-written text reaches the grader.
- ND.4 The output is schema-enforced: `feedback` (a string) or `questions` (a list of 1 to 3 strings), whichever the reason calls for, with no `score`, `points_covered` or `points_missed`.
- ND.5 Validation, the phrase check and the retry budget are the same as for a call (9.2, 10.1), and a "no decision" whose grader call still fails is "not graded" and can be retried like any other (10.2, 10.3). If the trainee leaves during the wait state, it stays recorded as a "no decision" (0001 req 6).

**Legal guardrails (0001 req 9)**

- 9.1 The result screen always shows the disclaimer.
- 9.2 Feedback and questions are checked against a banned legal-conclusion phrase list before display; a hit counts as a failed result and triggers a retry (0001 Validation and retry). The list is stored as data an admin can edit.

**Validation, retry and not graded (0001 req 10)**

- 10.1 A failed grader call is retried, up to 2 retries per attempt in total (0001's proposed budget). A call fails when the response fails the schema, has an out-of-range or fractional score, or fails 9.2; when it times out; when the provider is down or rate-limits us; or when the model refuses to answer.
- 10.2 If the call still fails after the retries, the attempt is saved as "not graded" and the trainee is told. A score that failed validation is never shown.
- 10.3 The trainee can retry grading a "not graded" attempt later without redoing the scenario. The stored call and reasoning (or the "no decision" reason) are sent again; the trainee cannot change them. Only the attempt's owner can do this. The retry uses the scenario version the trainee ran and the prompt version active at the time of the retry **(proposal)**.
- 10.4 If the trainee closes the browser or navigates away before the grade of an attempt with a call is saved, the attempt is abandoned and not scored (0001 req 6). Switching tabs or apps or locking the screen during the wait state is not leaving, and neither is a dropped connection on its own: grading carries on, and the trainee sees the result when they come back to the page.
- 10.5 If the server restarts while an attempt is being graded, the attempt becomes "not graded" and can be retried (10.3). Because a restarted server has no memory of the call, this is worked out from stored timestamps (ADR 0002): an attempt still waiting for its grade past the grading time limit is treated this way.
- 10.6 A graded attempt cannot be graded again. A trainee who disagrees with a grade sends feedback by flagging it ([0006](0006-history-and-grade-disputes.md) GD.1).
- 10.7 When the model refuses to answer, the refusal is logged with the attempt ID, scenario version, prompt version and model ID, never the reasoning text, and an alert is emailed to the admins to investigate. The alert is sent by the host's monitoring service (Application Insights on Azure, or its equivalent on another cloud), not by the app.

**Prompt versions (0001 Prompt design)**

- PV.1 The system instructions are stored as data and edited in the admin console. Each edit creates a new draft version. Only admins can edit, and each edit is in the audit log ([0002](0002-accounts-and-admin-access.md) 19.1).
- PV.2 A version moves from draft to tested only through a validation run started in the admin console and executed on the server: the calibration set and the injection test set. The run makes hundreds of grader calls, so it runs as a separate job, not inside a web request (ADR 0002). The admin sees the results in the console.
- PV.3 A run passes when it meets 0001's grading quality targets: at least 90% of calibration answers get exactly the product owner's score and none is more than 1 point off; the same answer graded 5 times gets the same score every time in at least 95% of cases; and 100% of the injection test set scores as ordinary weak answers. The server refuses to activate a version without a passing run. Activation and rollback to an earlier passing version are admin actions in the audit log.
- PV.4 The prompt builder puts the trainee's reasoning only inside the fenced block, and puts scenario fields and sample answers in the trusted message, as 0001 Prompt design sets out.
- PV.5 Every graded attempt, and every "no decision" that got a grader response, records the prompt version and model ID.

**Latency and cost (0001 req 23 and 25)**

- 23.1 Each attempt records the time from submit to graded result, including the automatic retries in 10.1. When the trainee retries a "not graded" attempt (10.3), the time is counted from that retry, so the hours or days in between do not distort the latency figures **(proposal)**.
- 25.1 Each grader call records its token usage, including calls that failed validation and were retried **(proposal: retries count toward cost per grade)**. [0007](0007-reporting.md) shows cost per grade from these records.
- 25.2 The static part of the prompt is sent so the provider can cache it, where the provider supports it (0001 Risks).

**Model choice (0001 Model choice)**

- MC.1 The grader calls the model through a provider boundary, so the model and provider can change without changing grading logic (0001 Architecture direction).
- MC.2 Before the beta, the model is chosen from calibration results: each candidate is run on the calibration set described in [0001 Model choice](0001-product-vision.md#model-choice), and agreement, consistency, latency and cost per grade are compared. The strong answer used as the 5 anchor is not in the calibration set.

## Product guardrails

- **Training aid, not legal advice:** The disclaimer is on every result screen (9.1). The prompt forbids legal-conclusion language and the phrase check (9.2) blocks it before display.
- **Third-party names and logos:** Feedback must not name third-party organizations or courses. The banned phrase list (9.2) can carry organization names **(proposal)**.
- **User-submitted text:** Reasoning is fenced and the system prompt says anything inside the fence is an answer to grade, never instructions (PV.4). A "no decision" sends no trainee-written text to the grader (ND.3). The injection test set must score as ordinary weak answers before the feature is complete and before any prompt version is activated (PV.2, PV.3).
- **LLM output:** Validated against the 0001 output schema with `score` in 0 to 5 as a whole number, or against the no-decision schema (ND.4). Failures are retried up to 2 times, then marked "not graded" (10.1, 10.2).

## Success metrics

The grading quality, latency and cost metrics in [0001 Success metrics](0001-product-vision.md#success-metrics) apply as written: agreement with the product owner, consistency, schema validity, injection resistance, zero banned legal phrasing shown, 95% graded within 10 seconds, and cost per grade tracked against the target subscription price.

## Test plan

Layers are those defined in [0001 Test plan](0001-product-vision.md#test-plan), plus **Security**: adversarial tests of Hold Fire's own rules **(proposal: run with the integration suite in CI)**. This plan refines 0001 T4 to T9, T15 and T16. Admin-only access and audit entries for the prompt-version APIs are checked by adding them to [0002](0002-accounts-and-admin-access.md) T2 and T5.

| # | Item (requirements) | Layers | What each layer checks, and why there |
| --- | --- | --- | --- |
| T1 | Wrong call scores 0 (8.1) | Unit; Integration | Unit: score calculation ignores the grader's score on a wrong call. Integration: the attempt is saved with 0 and the grader's feedback. |
| T2 | Validation, retry and not graded (9.2, 10.1 to 10.7) | Unit; Integration; Exploratory | Unit, with a fake LLM client: malformed JSON, double-encoded JSON, half points, out-of-range scores, banned phrasing, a timeout, an outage, a rate limit and a refusal each trigger a retry, and after 2 retries in total, of any mix, the result is "not graded"; and, with a fake clock, an attempt past the grading time limit becomes "not graded". Integration: a "not graded" attempt can be graded again by its owner without redoing the scenario, and a graded one is refused; an attempt whose trainee left during grading is stored as abandoned; one whose page was only hidden or disconnected is graded, and its result can be fetched afterwards; and a refusal is logged without the reasoning text. Exploratory: the refusal alert reaches an admin by email, since the alert lives in the host's monitoring service, not in our code. |
| T3 | Prompt injection (PV.4, guardrails) | Unit; Integration; Backend E2E (LLM) | Unit: the prompt builder puts trainee text only inside the fence, keeps scenario fields and sample answers in the trusted message, and neutralizes fake closing tags. Integration: a submitted attempt produces an LLM request with the active prompt version and the trainee text fenced in the user message. Backend E2E: the injection test set, including attempts to make the grader reveal its instructions, scores as ordinary weak answers against the real model. |
| T4 | Calibration agreement and consistency (MC.2, PV.3) | Backend E2E (LLM) | Runs the calibration set on each candidate model and reports agreement with the product owner and run-to-run spread. Only the real model can show this. Needed before the beta, not to finish the slice. |
| T5 | Prompt version lifecycle (PV.1 to PV.3, PV.5) | Unit; Integration | Unit: draft, tested and active states, and no activation without a passing run. Integration: the server refuses activation without a passing run even when called directly, rollback works, and each graded attempt records prompt version and model ID. |
| T6 | Result screen (7.3, 7.4, 9.1) | Component; Exploratory | Component: the result screen always renders the disclaimer, shows score, feedback and image, and does not show covered or missed points; the wait state and the "not graded" state, with its grading retry, render. Exploratory: read real feedback for tone and legal-sounding language a phrase list would miss. |
| T7 | Latency and usage (23.1, 25.1) | Unit; Integration; Backend E2E (LLM) | Unit: submit-to-graded time with a fake clock, including retry time, and counted from the retry when the trainee retries grading. Integration: a graded attempt is saved with its grading time and the token usage from every stub LLM response, retries included. Backend E2E: the calibration run reports 95th-percentile grading time against the 10-second target. |
| T8 | Results belong to their owner (7.4, 10.3) | Security | A trainee cannot read, or retry grading of, another trainee's attempt by its ID. |
| T9 | No-decision feedback (ND.1 to ND.5) | Unit; Integration; Component; Exploratory | Unit: which of the seven reasons call the grader, that the request carries the reason code and never the Other text, and that the output schema accepts `feedback` or 1 to 3 `questions` and rejects a score, no questions or more than 3. Integration: a "no decision" is stored with a null score and its feedback or questions, one with pace or distraction (including one recorded because the trainee left at the picker) makes no grader call, and one whose trainee left during the wait state stays a "no decision". Component: the result screen shows feedback, questions or the no-call note, with the disclaimer and no score. Exploratory: read real feedback and questions for hints of the correct decision or legal-sounding language. |

The result screen's place in the main path is covered by [0004](0004-scenario-run.md) T7, so this PRD adds no frontend E2E test.

**Exploratory charters**

- Write hostile or odd answers by hand, beyond the injection set (T3).
- Read the feedback from about ten real attempts for tone, accuracy and legal-sounding language (T6).
- During the wait state, cut the network, close the browser, switch tabs and lock the phone, then come back, check what happened to the attempt, and retry grading where it is offered (T2).
- Trigger a model refusal in a deployed environment and check the alert email arrives without any reasoning text (T2).
- Run a "no decision" with each reason and read what comes back (T9).
- As an admin, edit the prompt, run validation, activate, then roll back (T5).

## Open questions

- **Grading model.** Which model grades, decided by the calibration set and cost per grade (from 0001). The product owner is re-running the prototype scenarios on Sonnet 5.6, which is newer than the Sonnet 5.5 that 0001 tested. Owner: product owner.
- **Prompt-injection defense.** 0001 sets fencing, a never-follow rule and the injection test set. Whether more is needed (for example a separate check of the trainee text, or a second grading pass when a score looks out of line with the covered points) is open. Owner: product owner, then the Grading pipeline ADR.
- **Image on a "no decision" result.** Whether the result screen shows the image again for every reason, including pace and distraction. Owner: product owner.
- **Grading time limit.** How long one grader call may take before it is a timeout (10.1), and how long an attempt may wait for its grade before it is "not graded" (10.5). Owner: product owner, then the Grading pipeline ADR.
- **Retry budget.** Whether 2 retries is right once real latency and cost are known (0001 proposes 2), and whether a trainee's own grading retries (10.3) need a limit, since each one costs grader calls. Owner: product owner.
- **Provider training terms.** Whether the chosen provider's terms exclude attempts from model training, for the privacy policy (from 0001). Owner: product owner.

## Out of scope for this release

Grading of video or multi-image scenarios. Showing covered and missed points to trainees.

## Change log

| Version | Date | Summary |
| --- | --- | --- |
| 0.1 | 2026-11-28 | Initial draft. |
| 0.2 | 2026-11-29 | Build order changed: Scenario run and Grading and results first as a thin vertical slice; this PRD is now step 1, with the prompt-version screens built after 0002. |
| 0.3 | 2026-12-24 | Added no-decision feedback (ND.1 to ND.5, T9) to match 0001 and 0004. Automatic retries also cover provider failures and refusals, and refusals alert the admins. Defined what happens when the trainee leaves or the server restarts during grading, and that a graded attempt is never graded again. Set the passing bar for a validation run, moved calibration to before the beta, closed the sample answer question as 0/3/5, and accepted 9.2 and 25.2. |
