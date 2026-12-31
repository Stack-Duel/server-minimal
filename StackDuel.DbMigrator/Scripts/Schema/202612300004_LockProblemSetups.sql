create function refuse_column_changes() returns trigger
language plpgsql
as $function$
declare
    editable text[] := coalesce(tg_argv::text[], '{}');
begin
    if to_jsonb(new) - editable is distinct from to_jsonb(old) - editable then
        raise exception 'Rows in % cannot be changed. Add a new version instead.', tg_table_name
            using errcode = 'restrict_violation';
    end if;

    return new;
end;
$function$;

create function refuse_late_changes() returns trigger
language plpgsql
as $function$
declare
    changed jsonb := case tg_op when 'DELETE' then to_jsonb(old) else to_jsonb(new) end;
    parent_created_at timestamptz;
begin
    execute format('select created_at from %I where id = $1', tg_argv[0])
        into parent_created_at
        using (changed ->> tg_argv[1])::uuid;

    if parent_created_at <> transaction_timestamp() then
        raise exception 'Rows in % can only be added in the transaction that creates their % row.',
            tg_table_name, tg_argv[0]
            using errcode = 'restrict_violation';
    end if;

    return null;
end;
$function$;

create function custom_type_names(document jsonb) returns setof text
language sql
immutable
as $function$
    select distinct type_name
    from (
        select regexp_replace(value #>> '{}', '(\[\]|\?)+$', '') as type_name
        from (
            select jsonb_path_query(document, '$.**.type') as value
            union all
            select jsonb_path_query(document, '$.**.returnType')
        ) as type_values
    ) as type_names
    where type_name not in ('integer', 'decimal', 'boolean', 'string', 'void')
$function$;

create function require_custom_type_references() returns trigger
language plpgsql
as $function$
declare
    missing text;
begin
    select string_agg(type_name, ', ')
    into missing
    from custom_type_names(jsonb_build_array(new.fields, new.methods)) as type_name
    where type_name <> new.name
      and not exists (
          select 1
          from custom_type_references reference
          where reference.custom_type_id = new.id
            and reference.name = type_name
      );

    if missing is not null then
        raise exception 'Custom type % uses types it is not linked to: %.', new.name, missing
            using errcode = 'check_violation';
    end if;

    return null;
end;
$function$;

create function require_code_signature_types() returns trigger
language plpgsql
as $function$
declare
    missing text;
begin
    select string_agg(type_name, ', ')
    into missing
    from (
        select type_name
        from custom_type_names(new.definition) as type_name
        where not exists (
            select 1
            from code_signature_types cst
            where cst.code_signature_id = new.id
              and cst.name = type_name
        )
        union
        select reference.name
        from code_signature_types cst
        join custom_type_references reference on reference.custom_type_id = cst.custom_type_id
        where cst.code_signature_id = new.id
          and not exists (
              select 1
              from code_signature_types linked
              where linked.code_signature_id = new.id
                and linked.custom_type_id = reference.referenced_type_id
          )
    ) as missing_types;

    if missing is not null then
        raise exception 'A code signature uses types it is not linked to: %.', missing
            using errcode = 'check_violation';
    end if;

    return null;
end;
$function$;

create function require_type_sources() returns trigger
language plpgsql
as $function$
begin
    if exists (
        select 1
        from problem_setups s
        join code_signature_types cst on cst.code_signature_id = s.code_signature_id
        join custom_types ct on ct.id = cst.custom_type_id
        where s.id = new.id
          and ct.methods <> '[]'
          and not exists (
              select 1
              from problem_setup_type_sources source
              where source.problem_setup_id = s.id
                and source.custom_type_id = ct.id
          )
    ) then
        raise exception 'A setup needs source code for every custom type that has methods.'
            using errcode = 'check_violation';
    end if;

    return null;
end;
$function$;

create trigger lock_custom_types
    before update on custom_types
    for each row execute function refuse_column_changes('description', 'created_by');

create trigger lock_custom_type_references
    before update on custom_type_references
    for each row execute function refuse_column_changes();

create trigger lock_custom_type_sources
    before update on custom_type_sources
    for each row execute function refuse_column_changes('created_by');

create trigger lock_code_signatures
    before update on code_signatures
    for each row execute function refuse_column_changes('created_by');

create trigger lock_code_signature_types
    before update on code_signature_types
    for each row execute function refuse_column_changes();

create trigger lock_test_suites
    before update on test_suites
    for each row execute function refuse_column_changes('name', 'created_by');

create trigger lock_test_cases
    before update on test_cases
    for each row execute function refuse_column_changes();

create trigger lock_problem_setups
    before update on problem_setups
    for each row execute function refuse_column_changes('superseded_at', 'created_by');

create trigger lock_problem_setup_test_suites
    before update on problem_setup_test_suites
    for each row execute function refuse_column_changes();

create trigger lock_problem_setup_type_sources
    before update on problem_setup_type_sources
    for each row execute function refuse_column_changes();

create trigger complete_custom_type_references
    after insert or delete on custom_type_references
    for each row execute function refuse_late_changes('custom_types', 'custom_type_id');

create trigger complete_code_signature_types
    after insert or delete on code_signature_types
    for each row execute function refuse_late_changes('code_signatures', 'code_signature_id');

create trigger complete_test_cases
    after insert or delete on test_cases
    for each row execute function refuse_late_changes('test_suites', 'test_suite_id');

create trigger complete_problem_setup_test_suites
    after insert or delete on problem_setup_test_suites
    for each row execute function refuse_late_changes('problem_setups', 'problem_setup_id');

create trigger complete_problem_setup_type_sources
    after insert or delete on problem_setup_type_sources
    for each row execute function refuse_late_changes('problem_setups', 'problem_setup_id');

create constraint trigger require_custom_type_references
    after insert on custom_types
    deferrable initially deferred
    for each row execute function require_custom_type_references();

create constraint trigger require_code_signature_types
    after insert on code_signatures
    deferrable initially deferred
    for each row execute function require_code_signature_types();

create constraint trigger require_problem_setup_type_sources
    after insert on problem_setups
    deferrable initially deferred
    for each row execute function require_type_sources();
