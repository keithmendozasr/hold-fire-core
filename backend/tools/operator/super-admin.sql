-- Creates the first super-admin, or recovers one who has lost their passkeys (PRD 0002 15.3, ADR 0005). Run it with psql, as someone with write access to the database:
--
--   psql "<connection string>" -v email=name@holdfire.app -v public_address=https://<the web app's address> -f super-admin.sql
--
-- It prints a passkey setup link that works once, within 10 minutes. Open it on the super-admin's own device.
-- For an existing super-admin it first removes every passkey and ends every session. It refuses any other account.

\set ON_ERROR_STOP on
\set QUIET on
\pset tuples_only on

BEGIN;

SELECT
    set_config('holdfire.email', lower(btrim(:'email')), true) AS email,
    set_config('holdfire.public_address', rtrim(:'public_address', '/'), true) AS public_address
\gset

-- The token goes from the server to psql only: sending it back in a statement could leave it in the server's log. Three random UUIDs give the hash more than 256 random bits to work from.
WITH secret AS MATERIALIZED (
    SELECT translate(
        encode(sha256(uuid_send(gen_random_uuid()) || uuid_send(gen_random_uuid()) || uuid_send(gen_random_uuid())), 'base64'),
        '+/=',
        '-_') AS token
)
SELECT
    token,
    set_config('holdfire.token_hash', encode(sha256(convert_to(token, 'UTF8')), 'hex'), true) AS token_hash
FROM secret
\gset

DO
$$
DECLARE
    address text := current_setting('holdfire.email');
    target accounts%ROWTYPE;
BEGIN
    IF address !~ '^[a-z0-9.!#$%&''*+/=?^_`{|}~-]+@holdfire\.app$' THEN
        RAISE EXCEPTION 'A super-admin must have an @holdfire.app email address.';
    END IF;

    IF current_setting('holdfire.public_address') !~ '^https?://[^/]+$' THEN
        RAISE EXCEPTION 'public_address must be the web app''s address, such as https://app.holdfire.app.';
    END IF;

    SELECT * INTO target FROM accounts WHERE email = address FOR NO KEY UPDATE;

    IF NOT FOUND THEN
        INSERT INTO accounts (id, email, role, can_read_reasoning, status, created_at, set_up_at)
        VALUES (uuidv7(), address, 'SuperAdmin', false, 'Active', now(), NULL)
        RETURNING * INTO target;

        INSERT INTO audit_entries (id, at, action, target_kind, target_id, role)
        VALUES (uuidv7(), now(), 'AccountCreated', 'Account', target.id, 'SuperAdmin');
    ELSIF target.role <> 'SuperAdmin' OR target.status <> 'Active' THEN
        RAISE EXCEPTION 'That address belongs to an account that is not an active super-admin.';
    END IF;

    -- Simpler than the app, which records an attempt waiting at the "no decision" picker as a distraction (PRD 0004) instead of abandoning it.
    UPDATE attempts
    SET state = 'Abandoned', ended_at = now()
    WHERE account_id = target.id AND state NOT IN ('Submitted', 'NoDecisionSubmitted', 'Abandoned');

    UPDATE sessions SET ended_at = now() WHERE account_id = target.id AND ended_at IS NULL;
    DELETE FROM passkeys WHERE account_id = target.id;
    UPDATE account_links SET cancelled_at = now() WHERE account_id = target.id AND used_at IS NULL AND cancelled_at IS NULL;

    INSERT INTO account_links (id, account_id, purpose, token_hash, created_at, expires_at)
    VALUES (
        uuidv7(),
        target.id,
        'PasskeySetup',
        decode(current_setting('holdfire.token_hash'), 'hex'),
        now(),
        now() + interval '10 minutes');

    INSERT INTO audit_entries (id, at, action, target_kind, target_id)
    VALUES (uuidv7(), now(), 'PasskeySetupLinkIssued', 'Account', target.id);
END
$$;

COMMIT;

\echo Open this link within 10 minutes. It works once and is not shown again:
\echo :public_address/passkey-setup#:token
