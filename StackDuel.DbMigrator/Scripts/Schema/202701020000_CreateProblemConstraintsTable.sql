create table problem_constraints (
    problem_version_id uuid not null references problem_versions (id) on delete cascade,
    position smallint not null check (position >= 1),
    kind varchar(20) not null check (
        kind in ('value', 'length', 'characters', 'nodes', 'depth', 'calls', 'rule')
    ),
    subject varchar(200) check (subject ~ '^[A-Za-z_][A-Za-z0-9_]*(\.[A-Za-z_][A-Za-z0-9_]*)?(\[[i-n]\])*$'),
    minimum numeric,
    maximum numeric,
    characters varchar(30) check (
        characters in ('lowercase_letters', 'letters', 'digits', 'letters_and_digits', 'letters_and_spaces')
    ),
    description varchar(500) check (description ~ '\S'),
    primary key (problem_version_id, position),
    check (minimum <= maximum),
    check (
        kind = 'value'
        or (coalesce(minimum, 0) >= 0 and coalesce(minimum % 1, 0) = 0 and coalesce(maximum % 1, 0) = 0)
    ),
    check ((subject is null) = (kind in ('calls', 'rule'))),
    check ((minimum is null) = (kind in ('characters', 'depth', 'rule'))),
    check ((maximum is null) = (kind in ('characters', 'rule'))),
    check ((characters is null) = (kind <> 'characters')),
    check ((description is null) = (kind <> 'rule')),
    check (kind <> 'depth' or maximum >= 1)
);

create unique index ux_problem_constraints_subject
    on problem_constraints (problem_version_id, kind, subject) nulls not distinct
    where kind <> 'rule';

create trigger lock_problem_constraints
    before update on problem_constraints
    for each row execute function refuse_column_changes();
