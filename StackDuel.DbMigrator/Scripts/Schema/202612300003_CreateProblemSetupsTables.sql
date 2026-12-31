create table custom_types (
    id uuid primary key,
    name varchar(100) not null check (name ~ '^[A-Z][A-Za-z0-9]*$'),
    description varchar(500) not null,
    encoding varchar(20) not null check (encoding in ('Properties', 'LinkedList', 'BinaryTree', 'Graph')),
    fields jsonb not null check (jsonb_typeof(fields) = 'array'),
    methods jsonb not null default '[]' check (jsonb_typeof(methods) = 'array'),
    created_at timestamptz not null default now(),
    created_by uuid references users (id),
    unique (id, name)
);

create index ix_custom_types_name_lower on custom_types (lower(name));

create table custom_type_references (
    custom_type_id uuid not null references custom_types (id) on delete cascade,
    name varchar(100) not null,
    referenced_type_id uuid not null,
    primary key (custom_type_id, name),
    foreign key (referenced_type_id, name) references custom_types (id, name),
    check (custom_type_id <> referenced_type_id)
);

create index ix_custom_type_references_referenced_type_id on custom_type_references (referenced_type_id);

create table custom_type_sources (
    id uuid primary key,
    custom_type_id uuid not null references custom_types (id),
    language_id smallint not null references languages (id),
    source_code text not null check (octet_length(source_code) <= 65536),
    created_at timestamptz not null default now(),
    created_by uuid references users (id),
    unique (id, custom_type_id, language_id)
);

create unique index ux_custom_type_sources_content
    on custom_type_sources (custom_type_id, language_id, md5(source_code));

create table code_signatures (
    id uuid primary key,
    test_type varchar(20) not null check (test_type in ('function', 'class')),
    definition jsonb not null,
    created_at timestamptz not null default now(),
    created_by uuid references users (id),
    unique (id, test_type),
    check (
        coalesce(
            jsonb_typeof(definition -> 'parameters') = 'array'
            and case test_type
                when 'function' then jsonb_typeof(definition -> 'returnType') = 'string'
                when 'class' then jsonb_typeof(definition -> 'methods') = 'array'
            end,
            false
        )
    )
);

create table code_signature_types (
    code_signature_id uuid not null references code_signatures (id) on delete cascade,
    name varchar(100) not null,
    custom_type_id uuid not null,
    primary key (code_signature_id, name),
    foreign key (custom_type_id, name) references custom_types (id, name)
);

create index ix_code_signature_types_custom_type_id on code_signature_types (custom_type_id);

create table test_suites (
    id uuid primary key,
    name varchar(200) not null,
    test_type varchar(20) not null check (test_type in ('function', 'class', 'stdio')),
    created_at timestamptz not null default now(),
    created_by uuid references users (id),
    unique (id, test_type)
);

create table test_cases (
    id uuid primary key,
    test_suite_id uuid not null,
    test_type varchar(20) not null,
    position integer not null check (position >= 1),
    name varchar(200) not null,
    is_sample boolean not null,
    input jsonb not null,
    expected_output jsonb not null,
    foreign key (test_suite_id, test_type) references test_suites (id, test_type) on delete cascade,
    check (
        case test_type
            when 'stdio' then jsonb_typeof(input) = 'string' and jsonb_typeof(expected_output) = 'string'
            when 'function' then jsonb_typeof(input) = 'array'
            when 'class' then coalesce(
                jsonb_typeof(input -> 'arguments') = 'array'
                and jsonb_typeof(input -> 'calls') = 'array'
                and jsonb_typeof(expected_output) = 'array',
                false
            )
        end
    )
);

create unique index ux_test_cases_position on test_cases (test_suite_id, position);

create table problem_setups (
    id uuid primary key,
    problem_version_id uuid not null references problem_versions (id) on delete cascade,
    language_id smallint not null,
    language_version varchar(20) not null,
    version_number integer not null check (version_number >= 1),
    test_type varchar(20) not null check (test_type in ('function', 'class', 'stdio')),
    code_signature_id uuid,
    entry_point varchar(200),
    starter_code text not null check (octet_length(starter_code) <= 65536),
    created_at timestamptz not null default now(),
    created_by uuid references users (id),
    superseded_at timestamptz,
    unique (id, test_type),
    unique (id, language_id),
    foreign key (language_id, language_version) references language_versions (language_id, version),
    foreign key (code_signature_id, test_type) references code_signatures (id, test_type),
    check ((test_type = 'stdio') = (code_signature_id is null)),
    check ((test_type = 'stdio') = (entry_point is null))
);

create unique index ux_problem_setups_number
    on problem_setups (problem_version_id, language_id, language_version, version_number);

create unique index ux_problem_setups_current
    on problem_setups (problem_version_id, language_id, language_version)
    where superseded_at is null;

create index ix_problem_setups_language_version on problem_setups (language_id, language_version);

create index ix_problem_setups_code_signature_id on problem_setups (code_signature_id);

create table problem_setup_test_suites (
    problem_setup_id uuid not null,
    test_suite_id uuid not null,
    test_type varchar(20) not null,
    position integer not null check (position >= 1),
    primary key (problem_setup_id, test_suite_id),
    foreign key (problem_setup_id, test_type) references problem_setups (id, test_type) on delete cascade,
    foreign key (test_suite_id, test_type) references test_suites (id, test_type)
);

create unique index ux_problem_setup_test_suites_position
    on problem_setup_test_suites (problem_setup_id, position);

create index ix_problem_setup_test_suites_test_suite_id on problem_setup_test_suites (test_suite_id);

create table problem_setup_type_sources (
    problem_setup_id uuid not null,
    custom_type_id uuid not null,
    language_id smallint not null,
    custom_type_source_id uuid not null,
    primary key (problem_setup_id, custom_type_id),
    foreign key (problem_setup_id, language_id) references problem_setups (id, language_id) on delete cascade,
    foreign key (custom_type_source_id, custom_type_id, language_id)
        references custom_type_sources (id, custom_type_id, language_id)
);

create index ix_problem_setup_type_sources_source_id on problem_setup_type_sources (custom_type_source_id);
