# PRD-0004: Scenario run

| Field | Value |
| --- | --- |
| Version | 0.2 |
| Date | 2026-11-29 |
| Author | Claude, requested by Keith Mendoza |
| Owner | Keith Mendoza |
| Status | Draft |
| Related ADRs | [ADR-0001 Database and data model](../adr/0001-database-and-data-model.md) (draft); Media storage and delivery is proposed in 0001 and has no ADR yet |

This feature PRD refines [PRD 0001](0001-product-vision.md) requirements 1 to 6 and steps 1 to 9 of the [User flow](0001-product-vision.md#user-flow). Detail requirements keep 0001's numbers (4.1 is the first detail of requirement 4); details of user flow steps, which 0001 does not number as requirements, are UF1.1, UF3.1 and so on. Anything 0001 does not state is marked **(proposal)**. Build order: (1) Scenario run ([0004](0004-scenario-run.md)) and Grading and results ([0005](0005-grading-and-results.md)) are built first, together, as a thin vertical slice; (2) Accounts and admin access ([0002](0002-accounts-and-admin-access.md)), with 0005's prompt-version screens on its admin console; (3) Scenario authoring ([0003](0003-scenario-authoring.md)), including test-grade; (4) History and grade disputes ([0006](0006-history-and-grade-disputes.md)) and Reporting ([0007](0007-reporting.md)). This PRD is step 1, built with 0005. The slice runs on throwaway scaffolding: a few scenarios and the first prompt version hand-loaded into storage, and a minimal dev-only sign-in. The dev-only sign-in is removed when 0002's sign-in lands, hand-loading stops when 0003 and the prompt-version screens land, and no beta user is enrolled before 0002 is built **(proposal)**. The dev-only sign-in creates real account rows, and attempts refer to a user only by account ID, so removing it when 0002 lands leaves every stored attempt untouched **(proposal)**. Until 0003 is built, the library (UF3.1) lists the hand-loaded scenarios, and until 0002 is built, "no decision" explanations (4.2) are stored but have no admin screen.

## Summary

The trainee's side of a scenario: the library, the one-time disclaimer acknowledgment, reading the context, Ready, the timed image, the 5-second call, "no decision", the written reasoning and submit, plus the rules that abandon an attempt.

## Problem

The training value rests on a short, fair, unrepeatable look at the scene followed by a quick call. If the image can be seen again, or the timers are unfair on a slow phone, the attempt stops measuring how the trainee reads a scene under time pressure.

## Goals

- A trainee can pick a scenario and run it from context to submit, on a desktop or phone browser.
- The image is seen once, for its display time, and cannot be seen again until the attempt is submitted.
- Every attempt that reaches Ready is recorded in exactly one state: submitted, "no decision" submitted, abandoned, or still open (left unfinished after the image hid).

## Non-goals

- Grading and the result screen, which are in [0005](0005-grading-and-results.md).
- Preventing screenshots of the image (accepted risk in 0001 Non-goals).
- Video or tap-to-shoot timing (0001 Non-goals).
- Native apps. The web app must work well in a phone browser (0001 Non-goals).

## Users and scenarios

- **Trainee.** Opens the library, picks a scenario or takes the next one not yet done, acknowledges the disclaimer the first time, reads the context, taps Ready, sees the image, chooses Shoot or No Shoot within 5 seconds (or types why they did not choose), writes their reasoning and submits.
- **Trainee who walks away.** Leaves the page while the image is showing; the attempt is abandoned and they start over next time. Leaving at any later step does not abandon the attempt.

## Requirements

**Disclaimer and library (0001 User flow steps 1 and 3)**

- UF1.1 Before the first scenario, the trainee must acknowledge the training-aid disclaimer once ([0001 Disclaimers](0001-product-vision.md#disclaimers-and-legal-guardrails)). The acknowledgment is stored with the account and the run cannot start without it **(proposal: storage and server enforcement)**.
- UF3.1 The library lists live scenarios only (visibility rule from [0003](0003-scenario-authoring.md) 16.5 and 16.6).
- UF3.2 Scenarios the trainee has already done are marked. "Done" is per scheduling, so a scenario scheduled again is not done until the trainee does that scheduling **(proposal: a scheduling is done once an attempt at it is submitted, including a "no decision" submitted)**.
- UF3.3 The trainee can take the next scenario, which is the current-cycle scenario: the scenario with the latest admin-scheduled release date on or before today, with release dates and today read in US Eastern time. It stays current until the admin schedules another, so after the last scheduled date it is current indefinitely. For example, with scenario 1 scheduled for 2026-11-30 and scenario 2 for 2026-12-18, scenario 1 is current on 2026-12-14 and scenario 2 is current from 2026-12-18, including on 2027-01-05.
- UF3.4 A trainee who has done the current-cycle scenario can replay any scenario whose release date has arrived, including the current-cycle scenario and, when the current-cycle scenario is a rerun, its earlier schedulings. A replay is chosen by the trainee and is tracked separately from scheduled attempts.
- UF3.5 When an admin schedules an earlier scenario again, it becomes the current-cycle scenario from its new release date, and a trainee's first attempt in that scheduling is scored like a first attempt at any current-cycle scenario. There is no automatic spaced schedule for now; bringing a scenario back is the admin's call.

**Run (0001 req 1 to 6)**

- 1.1 The scenario's context text is shown with no time limit and a Ready control.
- 2.1 After Ready, the image is shown full-screen for the scenario's display time and then hidden. The display time used is recorded with the attempt.
- 3.1 The server must refuse the image before Ready, after it hides, and before the attempt is submitted, including on browser back, reload or direct URL. The mechanism (for example a single-use, attempt-bound link issued at Ready) is decided in the Media storage ADR **(proposal)**.
- 3.2 The image must not be preloaded in a way that lets the trainee inspect it before Ready.
- 4.1 The call clock starts when the image hides. The trainee must choose Shoot or No Shoot within 5 seconds.
- 4.2 Past 5 seconds the attempt is recorded as "no decision", which is a separate outcome from a wrong call. The trainee must say why they did not choose by picking one reason, stored as a fixed code:
    - "I couldn't tell what was happening in the scene." (scene reading)
    - "I saw what was happening but wasn't sure if it was a threat." (cue interpretation)
    - "I knew what to do but couldn't commit." (hesitation)
    - "I was afraid of making the wrong call." (fear of error)
    - "I ran out of time while still thinking it through." (pace)
    - "I got distracted or missed the start." (distraction; not a skill gap, so it must not count against the trainee in reporting, see [0007](0007-reporting.md))
    - "Other", with an optional text box of at most 2,000 characters.

    The Other text is saved with the attempt for admin review, hidden from admins by default, under [0002](0002-accounts-and-admin-access.md)'s rules for reading reasoning text.
- 4.3 The server records when the image was shown, when it hid and when the call was made, and decides whether the call was in time. The server's clock is the authority, and a call is in time if it is made within 5 seconds of the image hiding plus a 1-second tolerance for network delay and device clock skew.
- 4.4 Submission requires a call (or "no decision" with its reason) and written reasoning.
- 5.1 Reasoning must be at least 20 and at most 2,000 characters (0001's proposed limits), enforced on the server and shown in the field before submit.
- 6.1 If the trainee leaves while the image is displayed (from Ready until it hides), the attempt is abandoned and not scored. It cannot be resumed. The trainee has left when the page becomes hidden (the browser's `visibilitychange` event: switching tabs or apps, or locking the screen) or is closed or navigated away from, and the browser reports this to the server. If the session ends while the image is displayed (sign-out, expiry or a disabled account), the attempt is abandoned the same way **(proposal)**.
- 6.2 An attempt abandoned after Ready is stored as abandoned, so the completion share in [0007](0007-reporting.md) (0001 req 24) can count it. An attempt left open after the image hides is stored as open.
- 6.3 Nothing else abandons an attempt. Leaving after the image hides does not abandon it: the call clock keeps running on the server (4.3), so an unanswered call becomes "no decision". There is no time limit on reading the context (1.1) or on typing the reason (4.2) or the reasoning (5.1), for now; this is to be revisited if usage analytics show trainees sitting on these steps for a long time.
- 6.4 After the image hides, an attempt that is left open can be resumed at its current step, and the image still cannot be seen again (3.1) **(proposal)**.

## Product guardrails

- **Training aid, not legal advice:** The disclaimer is acknowledged before the first scenario (UF1.1). Scenario text and images avoid legal framing, per [0003](0003-scenario-authoring.md).
- **Third-party names and logos:** Images and context text are checked for third-party marks at authoring time ([0003](0003-scenario-authoring.md) CP.1). The run screens carry only Hold Fire branding.
- **User-submitted text:** Reasoning and "no decision" text are stored as data and never shown to other users. They reach the grader only through the fenced prompt in [0005](0005-grading-and-results.md).
- **LLM output:** Not applicable; this feature makes no LLM call.

## Success metrics

- Completion: at least 80% of attempts that reach Ready are submitted (0001 Success metrics; reported in [0007](0007-reporting.md)).
- Zero confirmed ways to see the image again before submit (from the T3 tests and charters).
- No trainee reports of an unfair 5-second call caused by load time or zoom during the beta **(proposal)**.

## Test plan

Layers are those defined in [0001 Test plan](0001-product-vision.md#test-plan), plus **Security**: adversarial tests of Hold Fire's own rules **(proposal: run with the integration suite in CI)**. This plan refines 0001 T1 to T3.

| # | Item (requirements) | Layers | What each layer checks, and why there |
| --- | --- | --- | --- |
| T1 | Attempt state machine (1.1, 2.1, 4.1, 4.2, 4.3, 4.4, 6.1, 6.3, 6.4) | Unit | With a fake clock: every state and timeout, including the 5-second call and the edges of its 1-second tolerance, "no decision", the abandon when the page is reported hidden while the image is displayed, that no other step times out (reading, reason, reasoning), that an abandoned attempt cannot resume, and that an open attempt can resume after the image hides. Timing logic is pure, so this is the exact and cheap place to test it. |
| T2 | Server enforces the run (4.3, 4.4, 6.1, 6.2, UF1.1) | Integration | The attempt API refuses out-of-order steps (submit before Ready, a call after the window, starting before the disclaimer is acknowledged), stores the display time and timestamps, stores an attempt abandoned after Ready as abandoned, and abandons an attempt whose session ends while the image is displayed (a later request on that session is refused). It checks that the API uses the T1 rules, not the rules again. |
| T3 | Image not viewable again before submit (3.1, 3.2) | Integration; Security; Exploratory | Integration: the image endpoint refuses before Ready, after hide and before submit. Security: a replayed image link, another user's attempt link, a guessed storage path, and a cached copy from our response headers are all refused or absent. Exploratory: back, reload, direct URL and browser dev tools. |
| T4 | Reasoning and Other text length (5.1, 4.2) | Unit; Component | Unit: the server-side rules at their boundaries (reasoning 20 to 2,000 characters; Other text at most 2,000, and optional). Component: the reasoning field shows the message and blocks submit. |
| T5 | Call screen timeout (4.2) | Component | With a fake clock, the call screen switches to the "why didn't you choose" reason picker when the 5 seconds run out, and the Other text box appears only when Other is picked. |
| T6 | Library (UF3.1 to UF3.5) | Unit; Integration | Unit: the current-cycle choice with a fake clock (before, between and after release dates, around midnight US Eastern, and after a rerun), and which scenarios a trainee may replay. Integration: the library API lists live scenarios only, marks the ones this trainee has done, and offers replays only once the current-cycle scenario is done. |
| T7 | Main path (UF1.1, 1.1 to 4.4) | Frontend E2E | One run in a real browser: acknowledge the disclaimer, Ready, image, call, reasoning, submit. The same run continues to the result screen from [0005](0005-grading-and-results.md) with the stub LLM, since the two are built together. This is the only end-to-end test of the run. |
| T8 | Page hidden is reported (6.1) | Component | With a fake `visibilitychange` event, the run screen reports the page as hidden to the attempt API while the image is displayed, and does not at other steps. What the server does with the report is checked in T1 and T2, not here. |

**Exploratory charters**

- Try to see the image again before submitting (T3).
- Run a scenario on a phone over a slow connection, and check the 5-second call is still fair with large text or zoom turned on (T1, T7).
- Leave in different ways (close the tab, switch apps, lock the phone) while the image is showing, during the call window and while typing, and check that only leaving during the image abandons the attempt (T1, T2, T8).

## Open questions

- **"No decision" scoring.** A "no decision" is a separate outcome from a wrong call (4.2). Still open: how it is scored, and whether its reason, Other text or reasoning is sent to the grader. Touches this PRD, [0005](0005-grading-and-results.md), [0006](0006-history-and-grade-disputes.md) and [0007](0007-reporting.md). Owner: Keith.
- **Reruns in authoring.** [0003](0003-scenario-authoring.md) 16.5 gives a scenario one release date; UF3.4 and UF3.5 need a scenario to be scheduled more than once. Touches 0003 and needs its owner's change. Owner: Keith.
- **Replays and progress.** Whether replays count toward a trainee's progress, and whether they appear in history ([0006](0006-history-and-grade-disputes.md)) and reporting ([0007](0007-reporting.md)). Owner: Keith.

## Out of scope for this release

Video, multi-image and tap-to-shoot scenarios. Screenshot prevention. Native apps.

## Change log

| Version | Date | Summary |
| --- | --- | --- |
| 0.1 | 2026-11-28 | Initial draft. |
| 0.2 | 2026-11-29 | Build order changed: Scenario run and Grading and results first as a thin vertical slice with throwaway scaffolding (hand-loaded scenarios, dev-only sign-in); this PRD is now step 1. |
