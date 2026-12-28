-- Carries out again a deletion that a restored backup has undone (ADR 0007). The API logged the account's ID as event 2001. Run it with psql, before the app takes traffic, once for each deletion logged since the backup was taken:
--
--   psql "<connection string>" -v account_id=<the logged account ID> -f repeat-deletion.sql
--
-- It cannot be undone and does not ask first. It keeps the same anonymous figures as the app, so change it together with AnonymousFigures.cs. The user was emailed the first time.

\set ON_ERROR_STOP on
\set QUIET on
\pset tuples_only on

BEGIN;

SELECT set_config('holdfire.account_id', :'account_id', true) AS account_id
\gset

DO
$$
DECLARE
    target uuid := current_setting('holdfire.account_id')::uuid;
    person uuid := gen_random_uuid();
BEGIN
    PERFORM 1 FROM accounts WHERE id = target FOR UPDATE;

    IF NOT FOUND THEN
        RAISE EXCEPTION 'No account has the ID %. It may have been deleted already.', target;
    END IF;

    -- An attempt still running counts as abandoned. The app would record one waiting at the "no decision" picker as a distraction (PRD 0004).
    INSERT INTO deleted_user_attempts (
        id,
        person_id,
        scenario_version_id,
        scheduling_id,
        kind,
        state,
        reached_ready,
        decision,
        no_decision_reason,
        no_decision_recorded_by_system,
        score,
        grading_status,
        grading_time_ms,
        prompt_version_id,
        grader_model_id,
        grader_calls,
        input_tokens,
        output_tokens,
        cache_read_tokens,
        cache_write_tokens,
        started_in_hour)
    SELECT
        gen_random_uuid(),
        person,
        attempt.scenario_version_id,
        attempt.scheduling_id,
        attempt.kind,
        CASE WHEN attempt.state IN ('Submitted', 'NoDecisionSubmitted') THEN attempt.state ELSE 'Abandoned' END,
        attempt.ready_at IS NOT NULL,
        attempt.decision,
        attempt.no_decision_reason,
        attempt.no_decision_recorded_by_system,
        attempt.score,
        CASE WHEN attempt.grading_status = 'Pending' THEN 'NotGraded' ELSE attempt.grading_status END,
        attempt.grading_time_ms,
        attempt.prompt_version_id,
        attempt.grader_model_id,
        usage.calls,
        usage.input_tokens,
        usage.output_tokens,
        usage.cache_read_tokens,
        usage.cache_write_tokens,
        date_trunc('hour', attempt.started_at, 'UTC')
    FROM attempts attempt
    CROSS JOIN LATERAL (
        SELECT
            count(*) AS calls,
            coalesce(sum(call.input_tokens), 0) AS input_tokens,
            coalesce(sum(call.output_tokens), 0) AS output_tokens,
            coalesce(sum(call.cache_read_tokens), 0) AS cache_read_tokens,
            coalesce(sum(call.cache_write_tokens), 0) AS cache_write_tokens
        FROM grading_runs run
        JOIN grader_calls call ON call.grading_run_id = run.id
        WHERE run.attempt_id = attempt.id
    ) usage
    WHERE attempt.account_id = target;

    INSERT INTO audit_entries (id, at, action, target_kind, target_id)
    VALUES (uuidv7(), now(), 'AccountDeleted', 'Account', target);

    DELETE FROM accounts WHERE id = target;
END
$$;

COMMIT;

\echo Deleted account :account_id
