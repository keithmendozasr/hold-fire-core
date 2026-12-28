# ADR-0007: Account deletion and the audit log

- **Status:** Accepted
- **Date:** 2026-12-27
- **Deciders:** Keith Mendoza (product owner and code owner)
- **Related PRDs:** PRD-0002, PRD-0007

## Context

[PRD 0002](../prd/0002-accounts-and-admin-access.md) asks for two things that pull against each other: a deletion that removes everything about a trainee (14.3, 14.5), and an audit log that is never edited or deleted (19.3). [ADR 0001](0001-database-and-data-model.md) left three questions about them open: how the audit log is made append-only, how deletion is carried out completely including backups, and what stays in report totals. PRD 0002 has since settled the last one: anonymous figures stay.

The forces on it:

- **Reported figures must not move when an account is deleted**, and a deleted user still counts once wherever users are counted ([PRD 0007](../prd/0007-reporting.md) 20.4). So the figures of one person have to stay grouped.
- **What is kept must not identify the user or link back to their account**, and must hold no text the trainee wrote and nothing the grader wrote about it (0002 14.5).
- **The audit log stays complete after a deletion**, so its entries name accounts by ID only (0002 19.5).
- **Backups hold deleted users' data** until they expire, and restoring one brings those accounts back.
- **One database login.** The app connects with one login, which owns the tables (ADR 0001).

## Decision

**Deletion removes rows.** Carrying out a deletion deletes the account row, and foreign keys delete everything that belongs to it: passkeys, links, sessions, attempts, image grants, grading runs and grader calls. A table added later that holds a trainee's data, such as grade disputes, must do the same. There is no "deleted" flag and no hidden copy.

**Anonymous figures.** In the same transaction, before the rows go, each finished attempt is copied to a separate table that holds only:

- a random ID for the row, and a random ID for the person, made during the deletion, shared by that person's rows and stored nowhere else;
- the scenario version, the scheduling, and whether the attempt was scheduled or a replay;
- its state, whether it reached Ready, the decision, the fixed "no decision" reason and whether the server recorded it;
- the score, grading status, grading time, prompt version and model, and the number of grader calls and their token usage;
- the start time, rounded down to the hour.

It has no foreign key to an account or an attempt, no text and no creation time. Rounding to the hour makes it harder to match a row to a log line. For the figures not to move, reports round every attempt's start time the same way, deleted user or not.

**Append-only audit log.** Audit entries are written in the same transaction as the action they record, so neither exists without the other. A database trigger refuses every `UPDATE`, `DELETE` and `TRUNCATE` on the table, and no API offers them. Entries refer to accounts and attempts by ID with no foreign key, so a deletion neither removes nor changes them.

**Backups.** Deleted data leaves backups when they expire. Each deletion also writes a log event with the account ID to the host's logs, which are outside the database. After restoring a backup, the operator carries out again the deletions logged since it was taken, before the app takes traffic. The account IDs are enough to find the accounts, because a restored backup still has them.

## Consequences

- A deletion cannot be undone except from a backup.
- Every new table that holds a trainee's data needs a cascading foreign key, and the deletion test has to cover it.
- A report reads two tables, live attempts and the figures of deleted users, and has to apply the same rules to both.
- Release-to-first-run time is accurate only to the hour.
- With about 20 beta users, someone who knows who trained when could guess whose rows some of the figures are. Rounding makes this harder but not impossible. This belongs with the deletion terms awaiting attorney input (0002 Open questions).
- The trigger stops bugs and stray SQL, not someone with owner access to the database, who can remove it. That access has to be limited and logged by the host (ADR 0005).
- The host has to keep its logs at least as long as its database backups, or a restore can bring back deleted users unnoticed. This has to be set up before the first deployment.
- Audit entries are kept forever, and a mistake in one can only be corrected by a later entry. The reason an admin types is the only free text in them, so the console asks for no names, email addresses or quotes there.

## Alternatives considered

- **Marking the account as deleted and blanking its text.** Simpler for reports, but the account ID would still tie every attempt together and to the audit log, which 14.5 rules out.
- **Keeping only totals per scenario.** The most private, but then a deleted user cannot count once across scenarios or in the weekly engagement figures.
- **The exact start time.** No rounding rule in reports, but easy to match to a host log.
- **Only the start date.** More private, but release-to-first-run time could then be given only in whole days.
- **A separate database login that can only add and read audit entries.** Stronger than a trigger. Not chosen for now: every environment would need two logins and grants kept in step with each migration. It can be added later without changing the table.
- **No database protection, only no API.** Meets the wording of 19.3, but a bug could change entries unnoticed.
- **Encrypting each user's text with its own key and destroying the key.** Would reach backups too, but ADR 0001 rules out encryption in the app.

## Dependencies and licensing

None. This uses PostgreSQL, which [ADR 0001](0001-database-and-data-model.md) already covers.
