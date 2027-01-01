create function have_distinct_names(elements jsonb) returns boolean
language sql
immutable
return case
    when jsonb_typeof(elements) is distinct from 'array' then false
    else not exists (
        select 1
        from jsonb_array_elements(elements) as element
        group by lower(replace(element ->> 'name', '_', ''))
        having count(*) > 1
    )
end;

create function is_name_and_type(element jsonb) returns boolean
language sql
immutable
return case
    when jsonb_typeof(element) is distinct from 'object' then false
    else element - array['name', 'type'] = '{}'
        and coalesce(element ->> 'name' ~ '^[A-Za-z_][A-Za-z0-9_]*$', false)
        and coalesce(jsonb_typeof(element -> 'type') = 'string', false)
end;

create function are_names_and_types(elements jsonb) returns boolean
language sql
immutable
return case
    when jsonb_typeof(elements) is distinct from 'array' then false
    else not exists (
        select 1
        from jsonb_array_elements(elements) as element
        where not is_name_and_type(element)
    ) and have_distinct_names(elements)
end;

create function is_method_signature(element jsonb) returns boolean
language sql
immutable
return case
    when jsonb_typeof(element) is distinct from 'object' then false
    else element - array['name', 'parameters', 'returnType'] = '{}'
        and coalesce(element ->> 'name' ~ '^[A-Za-z_][A-Za-z0-9_]*$', false)
        and coalesce(jsonb_typeof(element -> 'returnType') = 'string', false)
        and are_names_and_types(element -> 'parameters')
end;

create function are_method_signatures(elements jsonb) returns boolean
language sql
immutable
return case
    when jsonb_typeof(elements) is distinct from 'array' then false
    else not exists (
        select 1
        from jsonb_array_elements(elements) as element
        where not is_method_signature(element)
    ) and have_distinct_names(elements)
end;

create function is_method_call(element jsonb) returns boolean
language sql
immutable
return case
    when jsonb_typeof(element) is distinct from 'object' then false
    else element - array['method', 'arguments'] = '{}'
        and coalesce(element ->> 'method' ~ '^[A-Za-z_][A-Za-z0-9_]*$', false)
        and coalesce(jsonb_typeof(element -> 'arguments') = 'array', false)
end;

create function are_method_calls(elements jsonb) returns boolean
language sql
immutable
return case
    when jsonb_typeof(elements) is distinct from 'array' then false
    else not exists (
        select 1
        from jsonb_array_elements(elements) as element
        where not is_method_call(element)
    )
end;

alter table custom_types
    drop constraint custom_types_fields_check,
    drop constraint custom_types_methods_check,
    add constraint custom_types_fields_check check (are_names_and_types(fields)),
    add constraint custom_types_methods_check check (are_method_signatures(methods)),
    add constraint custom_types_names_check check (have_distinct_names(fields || methods));

alter table code_signatures
    drop constraint code_signatures_check,
    add constraint code_signatures_check check (
        case
            when jsonb_typeof(definition) <> 'object' then false
            when not are_names_and_types(definition -> 'parameters') then false
            when test_type = 'function' then
                definition - array['parameters', 'returnType'] = '{}'
                and coalesce(jsonb_typeof(definition -> 'returnType') = 'string', false)
            else
                definition - array['parameters', 'methods'] = '{}'
                and are_method_signatures(definition -> 'methods')
        end
    );

alter table test_cases
    drop constraint test_cases_check,
    add constraint test_cases_check check (
        case test_type
            when 'stdio' then jsonb_typeof(input) = 'string' and jsonb_typeof(expected_output) = 'string'
            when 'function' then jsonb_typeof(input) = 'array'
            when 'class' then coalesce(
                jsonb_typeof(input -> 'arguments') = 'array'
                and are_method_calls(input -> 'calls')
                and jsonb_typeof(expected_output) = 'array',
                false
            )
        end
    );
