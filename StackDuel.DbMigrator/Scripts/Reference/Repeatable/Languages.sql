insert into languages (id, slug, name, is_active)
values
    (1, 'javascript', 'JavaScript', true),
    (2, 'typescript', 'TypeScript', true),
    (3, 'python', 'Python', true),
    (4, 'java', 'Java', true),
    (5, 'csharp', 'C#', true),
    (6, 'cpp', 'C++', true),
    (7, 'go', 'Go', true),
    (8, 'rust', 'Rust', true),
    (9, 'kotlin', 'Kotlin', true),
    (10, 'swift', 'Swift', true),
    (11, 'ruby', 'Ruby', true),
    (12, 'php', 'PHP', true)
on conflict (id) do update
set slug = excluded.slug,
    name = excluded.name,
    is_active = excluded.is_active;

with supported (language_id, versions) as (
    values
        (1, array['26', '24', '22']),
        (2, array['26', '24', '22']),
        (3, array['3.15', '3.14', '3.13', '3.12']),
        (4, array['27', '25', '21']),
        (5, array['11', '10']),
        (6, array['14']),
        (7, array['1.27', '1.26']),
        (8, array['1.100']),
        (9, array['2.5', '2.4']),
        (10, array['6.2']),
        (11, array['4.0', '3.4', '3.3']),
        (12, array['8.6', '8.5', '8.4', '8.3'])
),
removed as (
    delete from language_versions existing
    where not exists (
        select 1
        from supported
        where supported.language_id = existing.language_id
          and existing.version = any(supported.versions)
    )
)
insert into language_versions (language_id, version)
select supported.language_id, unnest(supported.versions)
from supported
on conflict (language_id, version) do nothing;
