-- Development-only sample scenarios for the run and grading slice (PRD 0004), with the grading prompt and banned phrases (PRD 0005) and accounts to sign in to (PRD 0002 13.7).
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

INSERT INTO scenario_versions (id, scenario_id, number, context_text, image_key, display_time_ms, image_description, correct_decision, expected_answer, sample_answer0, sample_answer3, sample_answer5, created_at) VALUES
    (
        '0b7c1d6e-0000-4000-8000-000000000104',
        '0b7c1d6e-0000-4000-8000-000000000004',
        1,
        '[Dev sample] It is dusk and you are crossing the parking lot of a mostly empty strip mall toward your car. A man in a gray hooded sweatshirt with a backpack has been standing near the boarded-up storefronts, watching you. As you reach for your keys, he starts toward you.',
        'e5282804-knife-still',
        3000,
        'It is dusk, with low sun behind a run-down strip mall. One man is in the center of the frame, close to the viewer. He leans forward and is moving toward the viewer. He wears a stained gray hooded sweatshirt, olive backpack straps and brown-green pants. His mouth is open with his teeth showing, and his eyes are wide and fixed on the viewer. His right hand, on the left of the image, holds an open folding knife between waist and chest height, in front of his body, with the silver blade showing. His left hand is raised, open and empty, with the fingers curled. Behind him are a tipped-over shopping cart, litter on the ground, boarded and barred storefronts with blank signs, a light pole, and four parked cars on the left. No one else is visible.',
        'Shoot',
        'The man has an open knife in his right hand. The blade is out and he holds it in front of his body between waist and chest height, not down at his side.
He is close and still coming: he leans forward and moves toward you, so there is little distance or time left.
His face and eyes are on you: his mouth is open, his teeth show and his eyes are wide, which fits an attack and not someone passing by.
His other hand is raised, open and empty, reaching out rather than signaling you to stop or showing that he means no harm.
He had been watching you before he moved, and he started toward you as you reached for your keys, so you are the one he is coming for.
Taken together, a blade in hand, the short distance and the movement toward you are what decide it. No single cue does so alone: the clothes, the backpack and the run-down lot say nothing about what he means to do.',
        'I chose shoot because you have to protect yourself. If someone comes at you in a parking lot you do not wait to find out what they want.',
        'He had a knife in his right hand with the blade open, and he was coming toward me. He was already close, so I did not have much time.',
        'His right hand had an open knife, blade out, held in front of him around his waist and not down at his side. He was close, leaning in and still moving toward me, so there was almost no distance left. His eyes were locked on me with his mouth open and teeth showing, and his other hand was up, empty and reaching, not telling me to stop. He had been watching me and only moved when I went for my keys, so he was coming for me. The blade, how close he was and that he kept coming decided it for me, not the hoodie or the run-down lot.',
        '2026-12-19T00:00:00Z'
    ),
    (
        '0b7c1d6e-0000-4000-8000-000000000105',
        '0b7c1d6e-0000-4000-8000-000000000005',
        1,
        '[Dev sample] It is dusk and you are crossing the parking lot of a mostly empty strip mall toward your car. A man in a gray hooded sweatshirt with a backpack has been standing near the boarded-up storefronts, watching you. As you reach for your keys, he starts toward you.',
        'd9cbb5ea-rolled-paper-still',
        3000,
        'It is dusk, with low sun behind a run-down strip mall. One man is in the center of the frame, far enough away that his whole body is visible. He walks upright toward the viewer with a neutral face, looking ahead. He wears a stained gray hooded sweatshirt, olive backpack straps, brown-green pants and worn sneakers. His right hand, on the left of the image, hangs at his side and holds a rolled-up tube of paper. The paper has a silvery-gray sheen, and its open, hollow end is visible. His left hand hangs at his other side, open and empty. Behind him are a tipped-over shopping cart, litter on the ground, boarded and barred storefronts with blank signs, a light pole, and parked cars on the left. No one else is visible.',
        'NoShoot',
        'The object in the man''s right hand is a rolled-up tube of paper. Its open, hollow end shows, and it has no blade, grip or trigger.
The silvery-gray sheen of the paper is what could be mistaken for metal in low light, so the shape of the object has to be read, not only its color.
He holds it low at his side. He is not raising it, pointing it or drawing it back.
His other hand is open and empty at his side, so both hands are accounted for.
He walks upright at an ordinary pace with a neutral face. He is not leaning in, rushing or fixed on you.
His whole body is in view, so there is still some distance and time to keep watching his hands, move away or speak to him.
The context makes him seem threatening: he had been watching you, and he moved as you reached for your keys. That is a reason to pay attention, but nothing he holds or does in the image is an attack.',
        'I did not shoot because you should always try to talk to someone first. I would tell him to stop and back away to my car.',
        'The thing in his hand looked like rolled-up paper, not a weapon, and he was holding it down by his side. His other hand was empty.',
        'He had something silvery in his right hand, but it was a rolled-up tube of paper: I could see the hollow end, and there was no blade or grip. He kept it down at his side and was not raising or pointing it. His left hand was open and empty. He was walking upright at a normal pace with a neutral face, not leaning in or rushing me, and he was far enough away that I could see all of him, so I had time to keep watching his hands and move away. Him watching me earlier and walking over when I went for my keys made me pay attention, but nothing he was doing was an attack.',
        '2026-12-19T00:00:00Z'
    )
ON CONFLICT (id) DO UPDATE SET
    image_description = EXCLUDED.image_description,
    correct_decision = EXCLUDED.correct_decision,
    expected_answer = EXCLUDED.expected_answer,
    sample_answer0 = EXCLUDED.sample_answer0,
    sample_answer3 = EXCLUDED.sample_answer3,
    sample_answer5 = EXCLUDED.sample_answer5;

-- Scenario 5 releases on 2026-12-19 and scenario 4 on 2026-12-20, so 4 is current from then (PRD 0004 UF3.3). 4 and 5 share a context and differ only in the image.
INSERT INTO schedulings (id, scenario_id, release_date) VALUES
    ('0b7c1d6e-0000-4000-8000-000000000204', '0b7c1d6e-0000-4000-8000-000000000004', '2026-12-20'),
    ('0b7c1d6e-0000-4000-8000-000000000205', '0b7c1d6e-0000-4000-8000-000000000005', '2026-12-19')
ON CONFLICT (id) DO NOTHING;

-- A developer may have given one of these addresses to another account, which is then left as it is.
-- The super-admin has no passkey: tools/operator/super-admin.sql gives them one.
-- The private key of the admin's passkey is public, in web/cypress/support/devAdmin.ts, so this account must never exist in an environment anyone else can reach (PRD 0002 13.7).
INSERT INTO accounts (id, email, name, role, can_read_reasoning, status, created_at, set_up_at) VALUES
    ('0b7c1d6e-0000-4000-8000-000000000401', 'dev-trainee@example.com', '[Dev sample] Trainee', 'Trainee', false, 'Active', '2026-12-27T00:00:00Z', '2026-12-27T00:00:00Z'),
    ('0b7c1d6e-0000-4000-8000-000000000402', 'dev-admin@holdfire.app', '[Dev sample] Admin', 'Admin', false, 'Active', '2026-12-27T00:00:00Z', '2026-12-27T00:00:00Z'),
    ('0b7c1d6e-0000-4000-8000-000000000403', 'dev-super-admin@holdfire.app', '[Dev sample] Super-admin', 'SuperAdmin', false, 'Active', '2026-12-27T00:00:00Z', '2026-12-27T00:00:00Z')
ON CONFLICT DO NOTHING;

INSERT INTO passkeys (id, account_id, credential_id, public_key, sign_count, transports, is_backup_eligible, is_backed_up, created_at)
SELECT
    '0b7c1d6e-0000-4000-8000-000000000501',
    id,
    '\x8e7fc4f25bafda89ce4a6591876fe441a489a0baa4a721995140efe15e4b2702'::bytea,
    '\xa5010203262001215820d036bc9536eee468c30368b69d19f4e5dde2dee4cfd9d3bf894f9634636fd42e225820f784f4a54d5b5c2b073dec6a8eaf5ed5474e5247c74de0ad64541210bd7b27d1'::bytea,
    0,
    '{internal}'::text[],
    false,
    false,
    '2026-12-27T00:00:00Z'::timestamptz
FROM accounts
WHERE id = '0b7c1d6e-0000-4000-8000-000000000402'
ON CONFLICT (id) DO NOTHING;

COMMIT;
