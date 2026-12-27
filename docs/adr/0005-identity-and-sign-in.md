# ADR-0005: Identity and sign-in

- **Status:** Accepted
- **Date:** 2026-12-27
- **Deciders:** Keith Mendoza (product owner and code owner)
- **Related PRDs:** PRD-0001, PRD-0002, PRD-0004

## Context

[PRD 0002](../prd/0002-accounts-and-admin-access.md) replaces the dev-only sign-in with real accounts for trainees, admins and super-admins. It leaves to this ADR the choice between password and passwordless, how a new user sets up sign-in (13.1) and how long links last (13.4). [PRD 0001](../prd/0001-product-vision.md#architecture-direction) asks whether to build identity or use a hosted provider, and how to keep it swappable.

The forces on it:

- **Portable, and runs with `docker compose up`.** Sign-in must work on AWS, Google Cloud and Azure, and on a developer machine with no cloud account ([ADR 0002](0002-backend-language-framework-and-hosting.md)).
- **Sessions are already ours.** The app keeps sessions in its own database behind a `SameSite=Strict` cookie and checks them on every request. Signing out or disabling an account must end them on the server, with set effects on running attempts (0002 13.3, 13.5).
- **Admins can reach sensitive text.** An admin account can manage users and, with permission, read trainees' reasoning (0002 17.4), so it needs stronger sign-in than a trainee account.
- **Only Hold Fire branding** on sign-in screens and messages (0002 Product guardrails).
- **No hints about who has an account** (0002 13.6).
- **One person runs the service at first.** The first super-admin has to be created before anyone can sign in, and has to be recoverable when nobody else can help.

## Decision

**Passwordless, built into the app.** We will build sign-in into the Hold Fire API, with no passwords and no hosted identity provider. There are two ways to sign in: a link sent by email, and a passkey. Accounts, passkeys, links and sessions are stored in Hold Fire's own database.

| | Trainee | Admin and super-admin |
| --- | --- | --- |
| Emailed sign-in link | Yes | Never |
| Passkey | Optional, as many as they want up to a limit of 10 | Required |
| Lost every passkey | Signs in with an emailed link and adds a new one | A super-admin issues a passkey setup link |

**Trainee sign-in.** The sign-in screen offers a passkey, and an email address field that sends a sign-in link. The link stays on offer to trainees who have a passkey, so they can sign in on a new device and add a passkey there. A signed-in trainee adds and removes passkeys in account settings.

**Admin sign-in.** Admins and super-admins sign in only with a passkey. A passkey setup link lets them register one and does nothing else: it starts no session, and they must then sign in with the new passkey. Each session records how it was started, and every admin API refuses a session that a passkey did not start. An admin with a passkey can add more while signed in as an admin, but cannot remove the last one.

**Admin addresses.** An admin or super-admin account must have an `@holdfire.app` email address, so Hold Fire controls the mailbox that receives its invitation and setup links. The server refuses to create an admin account, or give an account an admin role, with any other address, and the operator script does the same.

**Admins who want to train.** After an admin or super-admin signs in with their passkey, they choose to continue as an admin or as a trainee. The choice is stored with the session and cannot be changed. A session is one or the other, never both: an admin session is refused by the training APIs, and a trainee session has only a trainee's access, whatever the account's role. To switch, they sign out and sign in again. Trainees never see the choice. An admin account's passkeys can be added or removed only in an admin session, so the longer trainee session cannot be used to gain admin access.

**Who can issue a passkey setup link.** Only a super-admin, from the console, or an operator with database access (below). An admin cannot request one from the sign-in screen, because then anyone who got into the admin's mailbox could register their own passkey. An admin who asks for a sign-in link gets an email saying to use their passkey, or to contact a super-admin if they have lost it. The screen shows what it shows everyone else.

Issuing a setup link always ends the account's sessions and removes its passkeys. This includes a super-admin sending or resending one to another admin or super-admin. The same happens when a trainee account is given an admin role, so a passkey registered with only an emailed link never opens an admin account.

**Invitations.** An admin enters the new user's email address, and Hold Fire sends the invitation. The link opens a page that asks for the user's name only. A trainee can then add a passkey or skip it, and is signed in. An admin's invitation asks for the name and then works as a passkey setup link. A trainee whose invitation has expired can request a new one from the expired page or by entering their email address on the sign-in screen. An expired admin invitation is sent again by a super-admin.

**Lifetimes.**

| Item | Lasts |
| --- | --- |
| Trainee invitation | 48 hours |
| Admin or super-admin invitation | 30 minutes |
| Passkey setup link sent by a super-admin | 30 minutes |
| Sign-in link | 10 minutes |
| Setup link from the operator script | 10 minutes |
| Trainee session, including an admin signed in as a trainee | Ends after 6 hours without use, or 12 hours after sign-in |
| Admin session | Ends after 1 hour without use, or 4 hours after sign-in |

Admin links are short because setting up an admin is an onboarding step done together with the super-admin, not something to get to later. There are no reset links, because there is no password to reset. The server enforces session lifetimes from the sign-in and last-use times stored with the session, not from the cookie's expiry alone.

**How links work.**

- A link carries 32 random bytes. The database stores only their SHA-256 hash, with the link's purpose, account and expiry.
- Each link works once. Using it is a single conditional update, so two simultaneous uses cannot both succeed. A new link cancels earlier unused links for that account.
- The token sits in the URL fragment (after `#`), which browsers do not send to servers, so it stays out of nginx and host access logs.
- Opening the page does not use up the link. The user presses a button, which posts the token. Mail scanners that open links therefore cannot spend them.
- Link addresses are built from the configured public address, never from the request's `Host` header.

**Requesting a link reveals nothing.** The request gets the same answer whether the address is unknown, disabled, a trainee's or an admin's. The answer always takes the same fixed time, which is also the time limit for sending the email, so response time does not give it away either. The fixed time is a setting, so the local stack and tests can keep it short. A failed send is logged without the address. No more than 5 links an hour are sent to one account, and requests are also limited by client address. Going over the per-account limit does not change the answer.

**Passkeys.** We will use the passkey support in ASP.NET Core Identity (`IPasskeyHandler<TUser>`), which is part of .NET 10. We use only that part of Identity, over a small store that reads and writes Hold Fire's own tables. We do not use Identity's user tables, password features, cookies or UI. Its settings:

- **User verification is required**, so a passkey always needs the device's PIN, fingerprint or face as well as the device. This is why admins need no separate second factor.
- **Passkeys are discoverable**, so signing in needs no email address and the screen never has to look one up.
- **The passkey domain and the allowed origin are configured**, not taken from the request. The domain is `holdfire.app` in production and `localhost` in development.
- **Attestation is not requested.** We do not restrict which brands of device can be used.
- **Each challenge is stored on the server, works once and expires after 5 minutes.** A registration challenge is tied to the account it was made for.

**Roles and status come from the database.** The cookie holds only the account and session IDs, as it does today. Role, reasoning-text permission and account status are read on each request, so a change takes effect at once and nothing in the cookie can be forged into a role.

**Ending sessions.** One shared operation ends sessions and abandons their running attempts in one transaction. Sign-out, disabling, deletion, a role change and a new setup link all use it. Disabling marks the sessions as ended, so re-enabling the account cannot bring them back. A pending deletion request is stored separately from account status, so the account keeps working (0002 14.6).

**First super-admin, and recovery.** An operator script in the repo, run with `psql` by someone with write access to the database, takes an email address and:

1. Creates the super-admin account if it does not exist. If it is an existing super-admin, it ends that account's sessions, abandons their running attempts and removes its passkeys. It refuses any other account.
2. Stores the hash of a new passkey setup link and prints the link once, for the operator to open.
3. Writes an audit entry showing that it was done from the database.

It sends no email, so it works before email is set up and when email is down. No account, password or link ships in the repo or in a migration for deployed environments.

**Boundaries.** The rest of the app sees only the account ID, role, permission and session (including what it is for), never how the user signed in, apart from the admin check above. Passkey verification sits behind an interface owned by Hold Fire, and so does sending email. The Email delivery ADR chooses the email provider and the local email stub.

**Development and tests.** The dev-only sign-in is removed. The migration ends every existing session, and accounts the slice created have no email address, so nobody can sign in to them. In place of the dev-only sign-in:

- The compose stack's development seed adds a trainee, an admin and a super-admin.
- Cypress E2E tests sign trainees in with a link read from the local email stub, and admins with Chromium's virtual passkey device, driven over the DevTools protocol. This replaces the E2E sign-in described in [ADR 0003](0003-frontend-framework-tooling-and-serving.md); the rest of that ADR stands.
- Integration tests sign in through the real endpoints, with a fake email sender and a small hand-written software passkey.

## Consequences

- There are no passwords to store, leak, reuse or reset, and a stolen copy of the database holds no usable link or passkey secret.
- Hold Fire owns security-critical code: links, sessions, rate limits and account recovery. Changes to it need careful review, and PRD 0002's security tests (T6) cover it.
- The `holdfire.app` mailboxes must exist before the first admin is invited, and should require multifactor sign-in, because they receive admin links.
- Someone who trains with a personal address needs a separate account to be an admin.
- A trainee account is only as safe as the trainee's mailbox, even with a passkey, because the emailed link always works.
- Admin invitations and setup links are the weak point for admin accounts: for up to 30 minutes, someone who can read that mailbox could register the first passkey. The super-admin and the new admin should do the setup together, so a link used by someone else is noticed at once.
- Trainees sign in at least once on each day they train. Those without a passkey need an emailed link each time.
- A session can reach its maximum length in the middle of a scenario run. The trainee then has to sign in again, and that attempt is abandoned.
- Trainees without a passkey cannot sign in when email is down or slow. A 10-minute link leaves little room for slow delivery, so delivery time matters when choosing the email provider.
- A link signs in the browser that opens it. Someone who requests it on a computer and opens it on a phone is signed in on the phone.
- Database write access is enough to take over the service. It already was, but the operator script makes it a supported path, so that access must be limited and logged by the host.
- With only one super-admin, losing their passkeys means running the operator script. A second super-admin, or a second passkey on another device, avoids that.
- Passkeys are tied to `holdfire.app`. The app can move to a subdomain, but moving to another domain makes every passkey stop working.
- Passkeys need HTTPS, except on `localhost`. Testing them from a phone against a developer machine needs an HTTPS address.
- The limit by client address needs the real address, which arrives through nginx and the host's proxy. Each deployment has to configure which proxies to trust.
- The E2E tests that sign in as an admin run only in Chromium-based browsers.
- Links need pages with their own addresses. The app can read the path when it loads, so this does not require a router.
- Used and expired links, challenges and sessions build up, and the scheduled sweep job has to delete them.

## Alternatives considered

- **A hosted identity provider (such as Auth0, Amazon Cognito or Microsoft Entra External ID).** It would take over the security-critical code. Not chosen: it adds a vendor that holds users' personal data and must be included in every account deletion, needs a stand-in for the local stack, and still leaves sessions, roles, invitations and disabling to us. The cloud providers' own services would also work against portability.
- **Microsoft Entra ID for admins only.** It would move admin setup and recovery out of the app. Not chosen for now: trainees still need the built-in sign-in, so there would be two systems, the local stack would need a stand-in identity server, and requiring passkeys needs a paid license. It can be added later through OpenID Connect without changing roles or sessions.
- **A self-hosted identity server (such as Keycloak).** Portable and runs in Docker, but it is another service and database to run, patch and brand, for one app with a small number of users.
- **Passwords.** Familiar, but they need reset links, strength rules and breach checks, and admins would still need a second factor.
- **Passkeys only.** The strongest option, but a trainee who loses their device would need an admin's help, which goes against PRD 0002's goal of recovering without help.
- **Emailed links for admins, with a one-time code as a second factor.** Codes can be phished. A passkey with user verification cannot be used on another site and is one step.
- **Text messages for recovery.** Not now. It needs phone numbers and another provider, and phone numbers can be hijacked.
- **Self-service setup links for admins.** More convenient, but it would make an admin's mailbox enough to take over the account.
- **The first super-admin's address in configuration, created when the app starts.** No database access needed, but it leaves a standing way to create a super-admin in the app's settings and does not cover recovery.
- **All of ASP.NET Core Identity.** Its user tables, password features and sign-in cookies duplicate or conflict with the accounts and sessions we have.
- **Fido2 (`fido2-net-lib`).** A fuller WebAuthn library, MIT licensed, with no need for Identity's types. Not chosen because it adds a third-party package and its dependencies to the most sensitive code, for features such as attestation that we do not use. It is the fallback if the built-in support falls short.

## Dependencies and licensing

| Dependency | Used for | License |
| --- | --- | --- |
| ASP.NET Core Identity (part of the ASP.NET Core 10 shared framework) | Passkey registration and sign-in checks | MIT |

No new package is added, and nothing here is copyleft. In the browser, passkeys use the built-in Web Authentication API. The email provider, its client library and the local email stub are chosen in the Email delivery ADR.
