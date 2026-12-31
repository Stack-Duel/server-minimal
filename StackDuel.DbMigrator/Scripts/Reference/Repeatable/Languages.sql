with listed as (
    insert into languages (id, slug, name, is_active)
    values
        (1, 'javascript', 'JavaScript', true),
        (3, 'python', 'Python', true),
        (4, 'java', 'Java', true),
        (5, 'csharp', 'C#', false),
        (6, 'cpp', 'C++', true)
    on conflict (id) do update
    set slug = excluded.slug,
        name = excluded.name,
        is_active = excluded.is_active
    returning id
)
update languages
set is_active = false
where id not in (select id from listed);

with supported (language_id, versions) as (
    values
        (1, array['26', '24', '22']),
        (3, array['3.15', '3.14', '3.13', '3.12']),
        (4, array['27', '25', '21']),
        (5, array['11', '10']),
        (6, array['14'])
),
retired as (
    update language_versions existing
    set is_active = false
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
on conflict (language_id, version) do update
set is_active = true;
