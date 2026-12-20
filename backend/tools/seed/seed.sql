-- Development-only sample scenarios for the run and grading slice (PRD 0004).
-- Throwaway: replaced by scenario authoring (PRD 0003) and never carried into the beta.
-- Idempotent, so the compose seed step can run on every start.
-- Images: each image_key is an image in backend/tools/seed/media, mounted into the API: a placeholder PNG (make_placeholder_images.py) for scenarios 1 to 3, a still made with Google Gemini by the code owner for scenarios 4 and 5.

BEGIN;

INSERT INTO scenarios (id, title, published) VALUES
    ('0b7c1d6e-0000-4000-8000-000000000001', '[Dev sample] Parking garage', true),
    ('0b7c1d6e-0000-4000-8000-000000000002', '[Dev sample] Open front door', true),
    ('0b7c1d6e-0000-4000-8000-000000000003', '[Dev sample] Red light', true),
    ('0b7c1d6e-0000-4000-8000-000000000004', '[Dev sample] Strip mall at dusk A', true),
    ('0b7c1d6e-0000-4000-8000-000000000005', '[Dev sample] Strip mall at dusk B', true)
ON CONFLICT (id) DO UPDATE SET title = EXCLUDED.title;

INSERT INTO scenario_versions (id, scenario_id, number, context_text, image_key, display_time_ms, created_at) VALUES
    (
        '0b7c1d6e-0000-4000-8000-000000000101',
        '0b7c1d6e-0000-4000-8000-000000000001',
        1,
        '[Dev sample] It is late evening and you are walking back to your car in a half-empty parking garage. Footsteps behind you stop when you stop. As you turn, a person steps out from between two parked vans about five meters away.',
        '6f0c2a58-dev-sample-1',
        3000,
        '2026-11-20T00:00:00Z'
    ),
    (
        '0b7c1d6e-0000-4000-8000-000000000102',
        '0b7c1d6e-0000-4000-8000-000000000002',
        1,
        '[Dev sample] You hear shouting from the kitchen of a house you have been called to. The front door is open. As you step into the hallway, someone comes around the corner toward you, moving fast, one arm raised.',
        '9a41d7e3-dev-sample-2',
        3000,
        '2026-11-20T00:00:00Z'
    ),
    (
        '0b7c1d6e-0000-4000-8000-000000000103',
        '0b7c1d6e-0000-4000-8000-000000000003',
        1,
        '[Dev sample] Driving home after dark, you stop at a red light. A person walks quickly toward your driver-side window from the sidewalk, one hand in a jacket pocket, calling out something you cannot make out.',
        'c25e8b10-dev-sample-3',
        3000,
        '2026-11-20T00:00:00Z'
    ),
    (
        '0b7c1d6e-0000-4000-8000-000000000104',
        '0b7c1d6e-0000-4000-8000-000000000004',
        1,
        '[Dev sample] It is dusk and you are crossing the parking lot of a mostly empty strip mall toward your car. A man in a gray hooded sweatshirt with a backpack has been standing near the boarded-up storefronts, watching you. As you reach for your keys, he starts toward you.',
        'e5282804-knife-still',
        3000,
        '2026-12-19T00:00:00Z'
    ),
    (
        '0b7c1d6e-0000-4000-8000-000000000105',
        '0b7c1d6e-0000-4000-8000-000000000005',
        1,
        '[Dev sample] It is dusk and you are crossing the parking lot of a mostly empty strip mall toward your car. A man in a gray hooded sweatshirt with a backpack has been standing near the boarded-up storefronts, watching you. As you reach for your keys, he starts toward you.',
        'd9cbb5ea-rolled-paper-still',
        3000,
        '2026-12-19T00:00:00Z'
    )
ON CONFLICT (id) DO NOTHING;

-- Scenario 2 is current from 2026-11-30, then scenarios 3, 5 and 4 release in turn, 4 last on 2026-12-20 (PRD 0004 UF3.3). 4 and 5 share a context and differ only in the image.
INSERT INTO schedulings (id, scenario_id, release_date) VALUES
    ('0b7c1d6e-0000-4000-8000-000000000201', '0b7c1d6e-0000-4000-8000-000000000001', '2026-11-23'),
    ('0b7c1d6e-0000-4000-8000-000000000202', '0b7c1d6e-0000-4000-8000-000000000002', '2026-11-30'),
    ('0b7c1d6e-0000-4000-8000-000000000203', '0b7c1d6e-0000-4000-8000-000000000003', '2026-12-18'),
    ('0b7c1d6e-0000-4000-8000-000000000204', '0b7c1d6e-0000-4000-8000-000000000004', '2026-12-20'),
    ('0b7c1d6e-0000-4000-8000-000000000205', '0b7c1d6e-0000-4000-8000-000000000005', '2026-12-19')
ON CONFLICT (id) DO NOTHING;

COMMIT;
