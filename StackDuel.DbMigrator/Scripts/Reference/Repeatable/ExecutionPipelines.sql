insert into execution_pipelines (id, name, engine, priority, is_active)
values ('01a2ce00-0000-7000-8000-000000000001', 'Judge0', 'judge0', 1, true)
on conflict (id) do update
set name = excluded.name,
    engine = excluded.engine,
    priority = excluded.priority,
    is_active = excluded.is_active;

insert into execution_pipeline_steps (
    pipeline_id, position, step_type, max_attempts, timeout_seconds, max_wait_seconds, delay_ms, max_delay_ms
)
values
    ('01a2ce00-0000-7000-8000-000000000001', 1, 'submit', 3, 30, 30, 1000, 10000),
    ('01a2ce00-0000-7000-8000-000000000001', 2, 'collect', 5, 15, 120, 300, 3000),
    ('01a2ce00-0000-7000-8000-000000000001', 3, 'evaluate', 3, 15, 15, 1000, 5000)
on conflict (pipeline_id, position) do update
set step_type = excluded.step_type,
    max_attempts = excluded.max_attempts,
    timeout_seconds = excluded.timeout_seconds,
    max_wait_seconds = excluded.max_wait_seconds,
    delay_ms = excluded.delay_ms,
    max_delay_ms = excluded.max_delay_ms;
