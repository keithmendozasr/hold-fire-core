# PRD-0002: Accounts and admin access

| Field | Value |
| --- | --- |
| Version | 0.4 |
| Date | 2026-12-27 |
| Author | Claude, requested by Keith Mendoza |
| Owner | Keith Mendoza |
| Status | Accepted |
| Related ADRs | [0001](../adr/0001-database-and-data-model.md) (database and data model), [0002](../adr/0002-backend-language-framework-and-hosting.md) (backend and hosting), [0003](../adr/0003-frontend-framework-tooling-and-serving.md) (frontend framework, tooling and serving), [0005](../adr/0005-identity-and-sign-in.md) (identity and sign-in), [0006](../adr/0006-email-delivery.md) (email delivery), [0007](../adr/0007-account-deletion-and-audit-log.md) (account deletion and the audit log) |

This feature PRD refines [PRD 0001](0001-product-vision.md) requirements 13, 14, 15, 17 and 19. Detail requirements keep 0001's numbers, so 13.1 is the first detail of 0001 requirement 13 and references to 0001 still resolve. Anything 0001 does not state is marked **(proposal)** until the owner accepts it. Build order: (1) Scenario run ([0004](0004-scenario-run.md)) and Grading and results ([0005](0005-grading-and-results.md)) are built first, together, as a thin vertical slice; (2) Accounts and admin access ([0002](0002-accounts-and-admin-access.md)), with 0005's prompt-version screens on its admin console; (3) Scenario authoring ([0003](0003-scenario-authoring.md)), including test-grade; (4) History and grade disputes ([0006](0006-history-and-grade-disputes.md)) and Reporting ([0007](0007-reporting.md)). This PRD is step 2; the step 1 slice is built. It replaces the slice's dev-only sign-in, and the admin console shell it adds is where 0005's screens for prompt versions (PV.1 to PV.3) and the banned phrase list (9.2) go.

## Summary

Sign-in, admin-created beta accounts, trainee deletion requests that an admin carries out, the admin console shell that every other feature adds its screens to, user management, the audit log, and logged access to trainees' reasoning text.

## Problem

0001 requires an account for everything, including a first scenario, and in iteration 1 Keith enrolls beta users himself ([0001 User flow](0001-product-vision.md#user-flow), step 2). Every other feature needs a signed-in user, and every admin screen needs one place to live and one set of access rules. Reasoning text is sensitive ([0001 Accounts and data](0001-product-vision.md#accounts-and-data)), so who can read it has to be controlled and recorded before any beta user's attempt is stored.

## Goals

- Keith can enroll a beta user, and that user can sign in, sign out and recover access without help.
- A trainee can ask for their account to be deleted, and an admin can carry it out completely.
- The admin console exists as a shell, available only to admins, that Scenario authoring, Grading, Grade disputes and Reporting add their screens to.
- Every admin action is in an audit log, and every read of a trainee's reasoning text is too.

## Non-goals

- Self sign-up. In the beta only an admin creates accounts, and the new user completes theirs from an invitation (13.1). Whether version 1 offers self sign-up stays open in 0001.
- Discount codes (0001 requirement 18). They depend on payments, and billing is deferred.
- Trainer, agency or cohort roles. 0001 lists these as later work.
- Third-party sign-in (for example "Sign in with ..." buttons). 0001 does not ask for it, and its branding would conflict with the no-third-party-logos guardrail.

## Users and scenarios

- **Admin (Keith).** Creates a beta account for a new user, finds a user to check their status and attempt count, disables or re-enables an account, carries out a pending deletion request, and reads the audit log. When reviewing a user's actions (for example a "no decision" with the Other reason, or a flagged grade), opens the reasoning text through the separate, logged permission.
- **Super-admin (Keith at first).** Set up as part of the first deployment. Manages admin accounts, decides which admins can read reasoning text, and can add another super-admin so the business does not depend on one person.
- **Trainee.** Receives an enrollment message, sets up sign-in, signs in and out, recovers access, and can request deletion of their account from their account settings.

## Requirements

**Account lifecycle (0001 req 13)**

- 13.1 An admin must be able to create a trainee account. The new user gets an invitation with a link, where they give their name and set up sign-in ([ADR 0005](../adr/0005-identity-and-sign-in.md)). A trainee whose invitation has expired can request a new one.
- 13.2 Everything in the app must require a signed-in user ([0001 User flow](0001-product-vision.md#user-flow), step 2), except what is needed to sign in, set up sign-in or recover access, and the host's health checks. The server enforces this on every API. The web app's own files are served to anyone (ADR 0003), so they must hold no user data.
- 13.3 The trainee must be able to sign out, and signing out must end the session on the server, not only in the browser. An attempt still running on that session is abandoned ([0004](0004-scenario-run.md) 6.1); one already submitted is still graded ([0005](0005-grading-and-results.md) 7.3).
- 13.4 Sign-in is passwordless. The trainee must be able to sign in, and recover access, with a link sent to their email address. Invitation, sign-in and passkey setup links must be single-use and expire; ADR 0005 sets how long each lasts.
- 13.5 A disabled account (17.2) must not be able to sign in, and its existing sessions must end when it is disabled, with the same effect on attempts as signing out (13.3). Re-enabling the account must not bring those sessions back.
- 13.6 The sign-in screens must not reveal whether an email address has an account.
- 13.7 The dev-only sign-in used by the run and grading slice ([0004](0004-scenario-run.md)) must be removed when this PRD's sign-in lands, along with every session it created, and must never be reachable in an environment beta users can reach. The local Docker Compose stack and the automated tests, which use it today, move to this PRD's sign-in, with development-only seeded accounts and a local email stub.
- 13.8 A trainee must be able to add and remove passkeys in their account settings, up to 10, and sign in with one instead of an emailed link. The emailed link stays available to them.
- 13.9 Admins and super-admins must sign in with a passkey, and never with an emailed link. Only a super-admin, or someone with access to the database, can issue an admin's passkey setup link. Issuing one removes the account's passkeys and ends its sessions, and the link gives no access by itself.
- 13.10 A session must end after a period without use, and at a maximum length even when in use. Both are shorter for admin sessions; ADR 0005 sets the times.

**Deletion (0001 req 14)**

- 14.1 A trainee must be able to request deletion of their account from their account settings. The request is recorded and deletes nothing by itself.
- 14.2 Pending deletion requests must be listed in the admin console.
- 14.3 When an admin carries out a deletion, the account, the trainee's stored reasoning text, "no decision" Other text, grade-dispute notes and attempt history (including the feedback, questions, and covered and missed points from grading) must be deleted, except for the anonymous figures in 14.5. Other users' data is untouched.
- 14.4 The trainee must be told, on the screen and by email, that their request was received and that an admin will carry it out within 10 business days.
- 14.5 A deleted user's attempts stay in report totals ([0007](0007-reporting.md)) as anonymous figures only. What is kept must not identify the user or link back to their account, and must hold no text the trainee wrote and no feedback, questions, or covered or missed points, since those describe what the trainee wrote.
- 14.6 Until an admin carries out the deletion, the account keeps working as before and the trainee can withdraw the request. Disabling and re-enabling the account does not lose the request.
- 14.7 When a deletion has been carried out, the former user must be told by email. The address is not kept afterwards.

**Admin console shell (0001 req 15)**

- 15.1 The admin console must be available only to admin accounts. The server enforces this on every admin API; hiding links in the browser is not the control.
- 15.2 The console provides navigation that feature PRDs add screens to: users (this PRD), scenarios and test-grade ([0003](0003-scenario-authoring.md)), prompt versions and the banned phrase list ([0005](0005-grading-and-results.md)), flag review ([0006](0006-history-and-grade-disputes.md)) and reports ([0007](0007-reporting.md)).
- 15.3 There must be a super-admin role. The first super-admin account is set up as part of the first deployment, directly in the database. The same way of doing it recovers a super-admin who has lost their passkeys. After that, a super-admin can add another super-admin in the admin console, for business continuity.
- 15.4 A super-admin can do everything an admin can and always has the reasoning-text permission (17.4). Only a super-admin can create, disable or delete an admin account, and grant or remove an admin's reasoning-text permission.
- 15.5 A super-admin can disable, delete or remove the role from another super-admin, but the last active super-admin cannot be disabled, deleted or lose the role.
- 15.6 After signing in, an admin or super-admin must choose to continue as an admin or as a trainee. A session is one or the other: signed in as a trainee, they have only a trainee's access. Switching takes signing out and signing in again.
- 15.7 An admin or super-admin account must have an `@holdfire.app` email address.

**User management (0001 req 17)**

- 17.1 An admin must be able to find a user and see their account status and attempt count.
- 17.2 An admin must be able to disable and re-enable an account.
- 17.3 An admin must be able to carry out a deletion request as set out in 14.3.
- 17.4 Admins must not see a user's reasoning text by default. Reading it needs a separate permission, held per admin account and granted by a super-admin; super-admins always have it (15.4). Anyone reading it, a super-admin included, must give a reason each time before the text is shown. Granting or removing that permission is itself an admin action in the audit log.
- 17.5 The reasoning-text permission covers every place reasoning appears in the admin console, including "no decision" Other text ([0004](0004-scenario-run.md) 4.2) and flagged attempts with their notes ([0006](0006-history-and-grade-disputes.md)). It also covers the feedback, questions, and covered and missed points stored with a trainee's attempt, because they describe what the trainee wrote. The fixed "no decision" reason is not trainee-written text and does not need the permission.

**Audit log (0001 req 19)**

- 19.1 Every admin write action must be recorded with who, what, when and the record it touched.
- 19.2 Every read of text covered by the reasoning-text permission (17.5) must be recorded the same way, with the reason given (17.4). This includes reads by a super-admin.
- 19.3 The audit log must be readable in the admin console and must not be editable or deletable through any API.
- 19.4 Audit entries must not copy reasoning text into the log.
- 19.5 Audit entries identify a trainee by account ID only, never by name or email address, so the log can stay complete after an account is deleted.

## Product guardrails

- **Training aid, not legal advice:** Not applicable here. The landing page disclaimer lives on the public site, and the acknowledgment before the first scenario is in [0004](0004-scenario-run.md).
- **Third-party names and logos:** Sign-in, enrollment and passkey setup screens and messages carry only Hold Fire branding.
- **User-submitted text:** Nothing in this feature is sent to an LLM. Reasoning text is only read here, under 17.4.
- **LLM output:** Not applicable.

## Success metrics

0001 sets no account metrics; these are this PRD's own.

- Every pending deletion request is carried out within 10 business days (14.4).
- Zero admin API calls succeed for a non-admin account, as shown by the authorization tests and the audit log.
- Every read of reasoning text has a matching audit entry with a reason.

## Test plan

Layers are those defined in [0001 Test plan](0001-product-vision.md#test-plan), plus **Security**: adversarial tests of Hold Fire's own access rules, such as forged roles, tampered sessions and other users' record IDs. Run with the integration suite in CI. Security tests try to get around a rule; integration tests check the rule as designed, so the two never repeat each other. This plan refines 0001 T10 and T11. Tests cover our use of the framework's passkey support (accounts, roles, sessions we issue), never its own checks of a passkey.

| # | Item (requirements) | Layers | What each layer checks, and why there |
| --- | --- | --- | --- |
| T1 | Account status rules (13.5, 14.1, 14.6, 15.5, 17.2, 17.3) | Unit | The account state machine (active, disabled, deletion requested, deleted) allows only the intended transitions, including withdrawing a deletion request and refusing to remove the last active super-admin. Pure logic, so it is tested once here and the integration tests below do not repeat each transition. |
| T2 | Admin authorization matrix (15.1, 15.3 to 15.6, 17.4, 17.5) | Integration | One table-driven test calls every admin API as anonymous, trainee, disabled user, admin signed in as a trainee, admin without the reasoning permission, admin with it and super-admin, and checks allow or refuse for each. Feature PRDs add their admin APIs to this table instead of writing their own authorization tests. |
| T3 | Enrollment and sign-in (13.1 to 13.5, 13.8 to 13.10, 15.3, 15.6, 15.7) | Integration; Frontend E2E | Integration: an admin-created account can sign in, a disabled account is refused, its sessions end and stay ended after it is re-enabled, disabling abandons a running attempt while a submitted one is still graded, and each kind of link works once, then fails, and fails after it expires. A trainee can sign in with a link or a passkey and an admin only with a passkey; a new setup link removes the old passkeys and ends sessions; sessions end at both limits; an admin session is refused by the training APIs; an admin account is refused with an address outside `@holdfire.app`; and the database script creates and recovers a super-admin. Frontend E2E: one run where an admin enrolls a user and that user signs in for the first time, which only a real browser shows end to end. |
| T4 | Deletion (14.1 to 14.5, 14.7) | Integration | A request alone deletes nothing; an admin deletion removes the account, reasoning, "no decision" Other text, dispute notes, and attempts with their grading results; what is kept for reports has no account ID, no trainee-written text and no feedback, questions or points; a second user's data is untouched. A request and a completed deletion each send their email, and a failed email undoes neither. |
| T5 | Audit log (19.1 to 19.5) | Integration | Table-driven over the admin write actions and the reasoning-read endpoints: each writes one entry with who, what, when and target, a reasoning read also records its reason and is refused without one, no entry contains reasoning text or a trainee's name or email address, and no API can change or delete an entry. Feature PRDs add their actions to this table. |
| T6 | Access-rule bypass (13.3 to 13.7, 13.9, 15.1, 15.6) | Security | A trainee session with a forged or edited role is refused on admin APIs; a session used after sign-out or after the account is disabled is refused; a replayed link is refused; link requests get the same response for known, unknown, disabled and admin emails; an admin's request for a sign-in link never yields one; an admin signed in as a trainee cannot change the account's passkeys; the slice's dev-only sign-in route is gone and a dev-only session is refused. |
| T7 | Deletion request screen (14.1, 14.4) | Component | The account settings screen asks for confirmation and then shows that the request was received and an admin will carry it out within 10 business days. |

**Exploratory charters**

- Walk through the admin console as a new admin: create a user, disable and re-enable them, carry out a deletion (T2, T4).
- As a trainee, try to reach admin pages and admin API URLs directly (T2, T6).
- Request deletion as a trainee and read what you are told (T7).

## Open questions

- **Age gate.** Minimum age and whether it is checked at enrollment (from 0001). Owner: Keith, with attorney input.
- **Retention of reasoning text.** How long attempts are kept short of account deletion (from 0001). Owner: Keith, with attorney input.
- **Deletion terms.** Attorney confirmation of the 10 business days (14.4) and of keeping anonymous figures after a deletion (14.5). Owner: Keith, with attorney input.

## Out of scope for this release

Discount codes (0001 requirement 18), deferred with billing. Trainer and agency roles. Third-party sign-in.

## Change log

| Version | Date | Summary |
| --- | --- | --- |
| 0.1 | 2026-11-28 | Initial draft. |
| 0.2 | 2026-11-29 | Build order changed: Scenario run and Grading and results first as a thin vertical slice; this PRD is now step 2 and replaces the slice's dev-only sign-in (13.7). |
| 0.3 | 2026-12-27 | Accepted most proposals and settled the open questions on self sign-up (admins create accounts in the beta), deletion turnaround (10 business days), reports after deletion (anonymous figures, 14.5) and the reasoning-text permission: super-admins hold and grant it (15.3, 15.4), it also covers grading feedback (17.5), and each read needs a reason (17.4). Brought in line with 0004, 0005 and ADRs 0001 to 0003 as built: "no decision" Other text instead of explanations, what ending a session does to attempts, stored grading results in deletion, and the banned phrase list in the console. Added how the local stack and tests sign in (13.7), the account while a deletion is pending (14.6), account IDs in audit entries (19.5), and protection of the last super-admin (15.5). Linked ADR 0005 and added its rules: passwordless sign-in (13.4), passkeys (13.8, 13.9), session limits (13.10), admins choosing to work as an admin or a trainee (15.6) and `@holdfire.app` addresses for admins (15.7). Linked ADR 0006 and added emails when a deletion is requested (14.4) and completed (14.7). Set the status to Accepted. |
| 0.4 | 2026-12-27 | Linked ADR 0007, which settles how deletion and the append-only audit log work. |
