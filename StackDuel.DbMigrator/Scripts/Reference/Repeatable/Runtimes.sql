with listed as (
    insert into execution_runtimes (
        engine, language_id, language_version, engine_runtime, cpu_time_limit_ms, memory_limit_kb
    )
    select 'judge0', supported.language_id, supported.version, supported.engine_runtime, 5000, 256000
    from (values
        (1, '22', '102'),
        (3, '3.14', '113'),
        (3, '3.13', '109'),
        (3, '3.12', '100'),
        (6, '14', '105')
    ) as supported (language_id, version, engine_runtime)
    join language_versions lv on lv.language_id = supported.language_id and lv.version = supported.version
    on conflict (engine, language_id, language_version) do update
    set engine_runtime = excluded.engine_runtime,
        cpu_time_limit_ms = excluded.cpu_time_limit_ms,
        memory_limit_kb = excluded.memory_limit_kb
    returning engine, language_id, language_version
)
delete from execution_runtimes existing
where engine = 'judge0'
  and not exists (
      select 1
      from listed
      where listed.language_id = existing.language_id
        and listed.language_version = existing.language_version
  );
