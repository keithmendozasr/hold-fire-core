# ADR-0006: Email delivery

- **Status:** Accepted
- **Date:** 2026-12-27
- **Deciders:** Keith Mendoza (product owner and code owner)
- **Related PRDs:** PRD-0001, PRD-0002

## Context

Sign-in depends on email: [ADR 0005](0005-identity-and-sign-in.md) sends invitations, sign-in links and admin setup links by email, and leaves the provider and the local email stub to this ADR. [PRD 0001](../prd/0001-product-vision.md#architecture-direction) requires email to be swappable.

The forces on it:

- **Speed.** A sign-in link lasts 10 minutes, and the request for it waits a fixed time for the email to be handed over (ADR 0005).
- **The emails carry access.** Anyone who reads a link in time can use it, so copies must not be left where others can read them.
- **Small volume.** The beta is about 20 people. The plan assumes all of them sign in by email, which is a few dozen emails a day.
- **Admins need `@holdfire.app` mailboxes** (0002 15.7), and those mailboxes should require multifactor sign-in (ADR 0005). None exist yet. DNS for the domain is at Namecheap.
- **Portable, with no cloud SDK in the app, and runs with `docker compose up`** with no cloud account ([ADR 0002](0002-backend-language-framework-and-hosting.md)).
- **Only Hold Fire branding** in messages (0002 Product guardrails).

## Decision

**Provider.** We will send email through Microsoft 365 (Exchange Online), which also hosts the `holdfire.app` mailboxes. The app sends with the Microsoft Graph `sendMail` call over HTTPS, which works the same from any cloud.

**Provider boundary.** Features call an interface owned by Hold Fire, `IEmailSender`, with a recipient, a subject and a body. It has two implementations:

- **Microsoft Graph**, for deployed environments. It uses plain HTTP calls, with no Microsoft SDK.
- **SMTP**, for the local stack. Most email services accept SMTP, so it is also the way to change provider with configuration alone. Outside the Development environment it requires TLS and a login.

The app does not start without a configured sender.

**Access to the mailbox.** The app signs in to Microsoft 365 as its own application, with a client secret injected as configuration like the other secrets in ADR 0002. Exchange's role-based access for applications limits it to sending as the no-reply mailbox. It is not given the tenant-wide permission to send mail, which would let it send as any admin.

**Sender and replies.** Emails come from a no-reply `holdfire.app` address, which is a shared mailbox. Each message gives the support address to contact. Both addresses are configuration.

**Emails sent.**

| Email | Sent to | When |
| --- | --- | --- |
| Invitation | New trainee, admin or super-admin | An admin or super-admin creates the account, or the invitation is sent again |
| Sign-in link | Trainee | They ask for one |
| Passkey setup link | Admin or super-admin | A super-admin issues one |
| Use your passkey | Admin or super-admin | Someone asks for a sign-in link for their address |
| Deletion requested | Trainee | They ask for their account to be deleted |
| Account deleted | Former trainee | An admin has carried out the deletion |

Alerts to admins, such as a model refusal, still come from the host's monitoring service, not from the app ([PRD 0005](../prd/0005-grading-and-results.md) 10.6).

**Content.** Each message is short, in plain text and simple HTML, with no remote images and no click or open tracking. Tracking would send sign-in links through someone else's server. Subjects never contain a link, a name or anything about training.

**No copies kept.** The app asks Graph not to save messages to Sent Items, so nobody with access to the no-reply mailbox can open a live link there.

**Sending and failures.** Email is sent during the request, because ADR 0002 rules out work after the response. Each send has a time limit, starting at 5 seconds, and is not retried automatically.

- **Sign-in links:** the screen shows the same answer whether or not the send worked (ADR 0005). The user can ask for another link.
- **Invitations and setup links:** the admin is told if the send failed and can send again.
- **Deletion requested:** the request stands even if the email fails, and the screen has already confirmed it.
- **Account deleted:** sent after the deletion is saved, using the address held in memory. If it fails, the admin is told, but it cannot be sent again because the address is gone.

Failures are logged with the kind of email and the error code, never the address, the body or the link.

**Local development and tests.** The compose stack runs Mailpit, a small mail server that catches every message and delivers none. Developers open its web inbox to click links. Cypress E2E tests read links through its API. Integration tests use an in-memory fake sender.

**DNS.** Before the first deployment, `holdfire.app` gets the mail records Microsoft 365 needs (MX, SPF and DKIM) and a DMARC record, all at Namecheap. DMARC starts in report-only mode and moves to rejecting forged mail once reports show our own mail passes.

## Consequences

- One service covers sending and mailboxes, so there is one supplier and one place to manage access.
- At least one paid Microsoft 365 license is needed, and one for each admin's own mailbox. Shared mailboxes for no-reply and support need no license of their own.
- Exchange Online allows 30 messages a minute and 10,000 recipients a day from a mailbox. That is far above the beta's needs, but it is not meant for bulk mail. Version 1 may need a dedicated sending service, which means new configuration or one new adapter.
- Graph confirms that it accepted a message, not that it was delivered. Bounces go to the no-reply mailbox, so someone has to look there when a user reports a missing email. Bounces can quote the original message, so access to that mailbox stays limited and it is emptied regularly.
- Microsoft 365 holds recipient addresses in its delivery logs for a limited time, including those of deleted users. This belongs in the deletion terms awaiting attorney input (PRD 0002).
- The client secret expires and has to be replaced before then. If it lapses, nobody can sign in by email, so an alert on its expiry and on failed sends must exist before the first deployment.
- The Graph implementation is not used by the local stack. Integration tests check it against a fake HTTP server, and it has to be tried by hand in a deployed environment before beta users are invited.
- A new domain has no sending reputation, so early messages may land in spam. Test with the mail services beta users have before inviting them.

## Alternatives considered

- **SMTP to Microsoft 365.** One implementation for everything. Not chosen for two reasons. It needs Microsoft's free security defaults turned off for the whole tenant, and those are what require multifactor sign-in without a paid Conditional Access license. It also saves every message to Sent Items, including live admin links. Password sign-in for it is being retired as well, so it would need OAuth anyway.
- **Google Workspace.** Comparable mailboxes and sending. Nothing in it outweighs the code owner's preference for Microsoft 365.
- **Azure Communication Services Email.** Built for apps to send mail, but Microsoft is retiring it on September 30, 2028.
- **A dedicated sending service (such as Amazon SES, Postmark or SendGrid).** Better delivery reporting and higher limits. Not chosen for the beta: mailboxes would still be needed, so it adds a second supplier that sees sign-in links, for a few dozen emails a day. It is the likely next step if volume grows.
- **The Microsoft Graph SDK.** Not needed for two HTTP calls, and ADR 0002 keeps cloud SDKs out of the app.
- **A queue with automatic retries.** More reliable, but it needs a background worker and stored messages, and a retried link could arrive after it has expired.
- **Writing local emails to the console or a file.** No extra container, but links are harder to use, and it puts sign-in links in logs, even if only locally.

## Dependencies and licensing

| Dependency | Used for | License |
| --- | --- | --- |
| Microsoft 365 (Exchange Online, Microsoft Graph) | Mailboxes and sending | Commercial service; nothing is redistributed |
| MailKit (with MimeKit.Core) | SMTP | MIT |
| Mailpit container image | Local mail server, development and tests only | MIT |

None is copyleft. Exact versions are pinned when they are added, at the latest stable release, following the hang-back rule in CLAUDE.md.
