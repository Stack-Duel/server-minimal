create table submissions (
    id uuid primary key,
    user_id uuid not null references users (id) on delete cascade,
    problem_setup_id uuid not null references problem_setups (id),
    kind varchar(20) not null check (kind in ('run', 'submit')),
    source_code text not null check (octet_length(source_code) between 1 and 65536),
    status varchar(30) not null check (
        status in (
            'queued', 'running', 'accepted', 'wrong_answer', 'compile_error',
            'runtime_error', 'time_limit_exceeded', 'failed'
        )
    ),
    compile_output text,
    created_at timestamptz not null default now(),
    completed_at timestamptz,
    check ((status in ('queued', 'running')) = (completed_at is null))
);

create index ix_submissions_user_id_created_at on submissions (user_id, created_at desc);

create index ix_submissions_unfinished on submissions (user_id) where completed_at is null;

create index ix_submissions_problem_setup_id on submissions (problem_setup_id);

create table submission_results (
    submission_id uuid not null references submissions (id) on delete cascade,
    position integer not null check (position >= 1),
    test_case_id uuid not null references test_cases (id),
    status varchar(30) not null check (
        status in ('accepted', 'wrong_answer', 'compile_error', 'runtime_error', 'time_limit_exceeded')
    ),
    actual_output text,
    stdout text,
    stderr text,
    runtime_ms integer,
    memory_kb integer,
    primary key (submission_id, position),
    unique (submission_id, test_case_id)
);

create index ix_submission_results_test_case_id on submission_results (test_case_id);

create table submission_jobs (
    id uuid primary key,
    submission_id uuid not null unique references submissions (id) on delete cascade,
    pipeline_id uuid not null references execution_pipelines (id),
    step_position smallint not null check (step_position >= 1),
    status varchar(20) not null check (status in ('pending', 'completed', 'failed')),
    state jsonb not null default '{}',
    available_at timestamptz not null default now(),
    claim_id uuid,
    failure_reason text,
    created_at timestamptz not null default now(),
    completed_at timestamptz,
    check ((status = 'pending') = (completed_at is null))
);

create index ix_submission_jobs_pipeline_id on submission_jobs (pipeline_id);

create table submission_job_attempts (
    job_id uuid not null references submission_jobs (id) on delete cascade,
    step_position smallint not null,
    attempt_number smallint not null check (attempt_number >= 1),
    step_type varchar(20) not null,
    status varchar(20) not null check (status in ('running', 'waiting', 'succeeded', 'failed', 'abandoned')),
    checks integer not null default 0,
    error text,
    started_at timestamptz not null,
    completed_at timestamptz,
    primary key (job_id, step_position, attempt_number)
);
