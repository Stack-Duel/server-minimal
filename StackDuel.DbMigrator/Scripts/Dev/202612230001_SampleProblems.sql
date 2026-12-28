insert into tags (id, name) values
    ('3f1b6a10-0000-4000-8000-000000000001', 'strings'),
    ('3f1b6a10-0000-4000-8000-000000000002', 'warmup'),
    ('3f1b6a10-0000-4000-8000-000000000003', 'arrays')
on conflict do nothing;

insert into problems (id, slug, title, status, question, difficulty, has_unpublished_changes, published_at, created_at) values
    (
        '7a1d0001-0000-4000-8000-000000000001',
        'hello-world',
        'Hello World',
        2,
        'Return the string "Hello, World!" exactly, with the comma, the space, and the exclamation mark. This is the warmup that proves the editor, the runner, and the grader all agree with each other.',
        50,
        false,
        now() - interval '2 days',
        now() - interval '2 days'
    ),
    (
        '7a1d0001-0000-4000-8000-000000000002',
        'goodbye-world',
        'Goodbye World',
        2,
        'Given a name, return "Goodbye, {name}!" with the name interpolated. When the name is empty or only whitespace, fall back to "Goodbye, World!" so the output is never ragged.',
        250,
        false,
        now() - interval '1 day',
        now() - interval '1 day'
    ),
    (
        '7a1d0001-0000-4000-8000-000000000003',
        'work-in-progress',
        'Work In Progress',
        1,
        'A draft that never leaves the studio. It exists so the catalogue endpoint has something it must refuse to list, which is the cheapest way to notice a broken status filter.',
        400,
        false,
        null,
        now()
    )
on conflict do nothing;

insert into problem_versions (id, problem_id, version_number, question, difficulty, published_at, superseded_at) values
    (
        '9e110001-0000-4000-8000-000000000001',
        '7a1d0001-0000-4000-8000-000000000001',
        1,
        'Return the string "Hello, World!" exactly, with the comma, the space, and the exclamation mark. This is the warmup that proves the editor, the runner, and the grader all agree with each other.',
        50,
        now() - interval '2 days',
        null
    ),
    (
        '9e110001-0000-4000-8000-000000000002',
        '7a1d0001-0000-4000-8000-000000000002',
        1,
        'Given a name, return "Goodbye, {name}!" with the name interpolated.',
        150,
        now() - interval '1 day',
        now() - interval '6 hours'
    ),
    (
        '9e110001-0000-4000-8000-000000000003',
        '7a1d0001-0000-4000-8000-000000000002',
        2,
        'Given a name, return "Goodbye, {name}!" with the name interpolated. When the name is empty or only whitespace, fall back to "Goodbye, World!" so the output is never ragged.',
        250,
        now() - interval '6 hours',
        null
    )
on conflict do nothing;

insert into problem_tags (problem_id, tag_id) values
    ('7a1d0001-0000-4000-8000-000000000001', '3f1b6a10-0000-4000-8000-000000000001'),
    ('7a1d0001-0000-4000-8000-000000000001', '3f1b6a10-0000-4000-8000-000000000002'),
    ('7a1d0001-0000-4000-8000-000000000002', '3f1b6a10-0000-4000-8000-000000000001'),
    ('7a1d0001-0000-4000-8000-000000000003', '3f1b6a10-0000-4000-8000-000000000003')
on conflict do nothing;
