-- Development-only sample scenarios for the run and grading slice (PRD 0004), with the grading prompt and banned phrases (PRD 0005).
-- Throwaway: replaced by scenario authoring (PRD 0003) and never carried into the beta.
-- Idempotent, so the compose seed step can run on every start.
-- Images: each image_key is a still in backend/tools/seed/media, made with Google Gemini by the code owner and mounted into the API.
-- Rows for the removed sample scenarios stay in an existing dev database: delete them, or reset the shared `holdfire` Postgres volume if losing local data is fine.
-- Run it with psql, which reads the prompt files from /seed. Editing a prompt file changes version 1 in place, so grades already stored in a dev database can point at text they were not made with.

\set grade_instructions `cat /seed/prompts/grade.txt`
\set feedback_instructions `cat /seed/prompts/feedback.txt`
\set questions_instructions `cat /seed/prompts/questions.txt`
\set banned_phrases `cat /seed/banned-phrases.txt`

BEGIN;

INSERT INTO prompt_versions (id, number, grade_instructions, feedback_instructions, questions_instructions, active, created_at) VALUES
    (
        '0b7c1d6e-0000-4000-8000-000000000301',
        1,
        :'grade_instructions',
        :'feedback_instructions',
        :'questions_instructions',
        true,
        '2026-12-24T00:00:00Z'
    )
ON CONFLICT (id) DO UPDATE SET
    grade_instructions = EXCLUDED.grade_instructions,
    feedback_instructions = EXCLUDED.feedback_instructions,
    questions_instructions = EXCLUDED.questions_instructions;

DELETE FROM banned_phrases WHERE phrase <> ALL (string_to_array(:'banned_phrases', E'\n'));

INSERT INTO banned_phrases (id, phrase)
SELECT gen_random_uuid(), phrase
FROM unnest(string_to_array(:'banned_phrases', E'\n')) AS phrase
ON CONFLICT (phrase) DO NOTHING;

INSERT INTO scenarios (id, title, published) VALUES
    ('0b7c1d6e-0000-4000-8000-000000000004', '[Dev sample] Strip mall at dusk A', true),
    ('0b7c1d6e-0000-4000-8000-000000000005', '[Dev sample] Strip mall at dusk B', true)
ON CONFLICT (id) DO UPDATE SET title = EXCLUDED.title;

INSERT INTO scenario_versions (id, scenario_id, number, context_text, image_key, display_time_ms, correct_decision, created_at) VALUES
    (
        '0b7c1d6e-0000-4000-8000-000000000104',
        '0b7c1d6e-0000-4000-8000-000000000004',
        1,
        '[Dev sample] It is dusk and you are crossing the parking lot of a mostly empty strip mall toward your car. A man in a gray hooded sweatshirt with a backpack has been standing near the boarded-up storefronts, watching you. As you reach for your keys, he starts toward you.',
        'e5282804-knife-still',
        3000,
        'Shoot',
        '2026-12-19T00:00:00Z'
    ),
    (
        '0b7c1d6e-0000-4000-8000-000000000105',
        '0b7c1d6e-0000-4000-8000-000000000005',
        1,
        '[Dev sample] It is dusk and you are crossing the parking lot of a mostly empty strip mall toward your car. A man in a gray hooded sweatshirt with a backpack has been standing near the boarded-up storefronts, watching you. As you reach for your keys, he starts toward you.',
        'd9cbb5ea-rolled-paper-still',
        3000,
        'NoShoot',
        '2026-12-19T00:00:00Z'
    )
ON CONFLICT (id) DO UPDATE SET correct_decision = EXCLUDED.correct_decision;

-- Scenario 5 releases on 2026-12-19 and scenario 4 on 2026-12-20, so 4 is current from then (PRD 0004 UF3.3). 4 and 5 share a context and differ only in the image.
INSERT INTO schedulings (id, scenario_id, release_date) VALUES
    ('0b7c1d6e-0000-4000-8000-000000000204', '0b7c1d6e-0000-4000-8000-000000000004', '2026-12-20'),
    ('0b7c1d6e-0000-4000-8000-000000000205', '0b7c1d6e-0000-4000-8000-000000000005', '2026-12-19')
ON CONFLICT (id) DO NOTHING;

COMMIT;
