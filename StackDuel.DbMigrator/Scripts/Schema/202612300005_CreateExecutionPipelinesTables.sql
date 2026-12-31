create table execution_pipelines (
    id uuid primary key,
    name varchar(100) not null,
    engine varchar(30) not null check (engine ~ '^[a-z0-9]+(-[a-z0-9]+)*$'),
    priority smallint not null default 1,
    is_active boolean not null default true
);

create unique index ux_execution_pipelines_name_lower on execution_pipelines (lower(name));

create table execution_pipeline_steps (
    pipeline_id uuid not null references execution_pipelines (id) on delete cascade,
    position smallint not null check (position >= 1),
    step_type varchar(20) not null check (step_type in ('submit', 'collect', 'evaluate')),
    max_attempts smallint not null check (max_attempts between 1 and 20),
    timeout_seconds smallint not null check (timeout_seconds between 1 and 300),
    max_wait_seconds smallint not null check (max_wait_seconds between 1 and 900),
    delay_ms integer not null check (delay_ms between 1 and 60000),
    max_delay_ms integer not null check (max_delay_ms between delay_ms and 600000),
    primary key (pipeline_id, position),
    unique (pipeline_id, step_type)
);

create table execution_runtimes (
    engine varchar(30) not null,
    language_id smallint not null,
    language_version varchar(20) not null,
    engine_runtime varchar(100) not null,
    cpu_time_limit_ms integer not null check (cpu_time_limit_ms between 1 and 60000),
    memory_limit_kb integer not null check (memory_limit_kb between 1 and 4194304),
    primary key (engine, language_id, language_version),
    foreign key (language_id, language_version) references language_versions (language_id, version) on delete cascade
);

create index ix_execution_runtimes_language_version on execution_runtimes (language_id, language_version);
