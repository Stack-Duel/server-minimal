create table input_scripts (
    id uuid primary key,
    kind varchar(20) not null check (kind in ('check', 'generator')),
    name varchar(200) not null check (name ~ '\S'),
    created_at timestamptz not null default now(),
    created_by uuid references users (id),
    unique (id, kind)
);

create table input_script_versions (
    id uuid primary key,
    input_script_id uuid not null,
    kind varchar(20) not null,
    version_number integer not null check (version_number >= 1),
    language_id smallint not null check (language_id in (1, 3)),
    language_version varchar(20) not null,
    source_code text not null check (octet_length(source_code) between 1 and 65536),
    created_at timestamptz not null default now(),
    created_by uuid references users (id),
    unique (id, kind),
    unique (input_script_id, version_number),
    foreign key (input_script_id, kind) references input_scripts (id, kind) on delete cascade,
    foreign key (language_id, language_version) references language_versions (language_id, version)
);

create index ix_input_script_versions_language_version on input_script_versions (language_id, language_version);

alter table problem_setups add unique (id, problem_version_id);

create table reference_solutions (
    id uuid primary key,
    problem_version_id uuid not null references problem_versions (id) on delete cascade,
    problem_setup_id uuid not null,
    version_number integer not null check (version_number >= 1),
    source_code text not null check (octet_length(source_code) between 1 and 65536),
    generator_version_id uuid,
    generator_kind varchar(20) not null generated always as ('generator') stored,
    check_version_id uuid,
    check_kind varchar(20) not null generated always as ('check') stored,
    input_parameters jsonb check (input_parameters is null or are_names_and_types(input_parameters)),
    input_template varchar(2000),
    created_at timestamptz not null default now(),
    created_by uuid references users (id),
    superseded_at timestamptz,
    unique (problem_version_id, version_number),
    check ((input_parameters is null) = (input_template is null)),
    foreign key (problem_setup_id, problem_version_id)
        references problem_setups (id, problem_version_id) on delete cascade,
    foreign key (generator_version_id, generator_kind) references input_script_versions (id, kind),
    foreign key (check_version_id, check_kind) references input_script_versions (id, kind)
);

create unique index ux_reference_solutions_current
    on reference_solutions (problem_version_id)
    where superseded_at is null;

create index ix_reference_solutions_problem_setup_id on reference_solutions (problem_setup_id);
create index ix_reference_solutions_generator_version_id on reference_solutions (generator_version_id);
create index ix_reference_solutions_check_version_id on reference_solutions (check_version_id);

create table generated_test_suites (
    test_suite_id uuid primary key references test_suites (id) on delete cascade,
    reference_solution_id uuid not null references reference_solutions (id) on delete cascade,
    seed bigint not null,
    created_at timestamptz not null default now(),
    retired_at timestamptz
);

create unique index ux_generated_test_suites_current
    on generated_test_suites (reference_solution_id)
    where retired_at is null;

create index ix_generated_test_suites_reference_solution_id on generated_test_suites (reference_solution_id);

create trigger lock_input_scripts
    before update on input_scripts
    for each row execute function refuse_column_changes('name', 'created_by');

create trigger lock_input_script_versions
    before update on input_script_versions
    for each row execute function refuse_column_changes('created_by');

create trigger lock_reference_solutions
    before update on reference_solutions
    for each row execute function refuse_column_changes(
        'superseded_at', 'created_by', 'generator_kind', 'check_kind'
    );

create trigger lock_generated_test_suites
    before update on generated_test_suites
    for each row execute function refuse_column_changes('retired_at');
