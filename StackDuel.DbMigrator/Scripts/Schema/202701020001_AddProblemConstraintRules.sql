create function are_choices(elements jsonb) returns boolean
language sql
immutable
return case
    when jsonb_typeof(elements) is distinct from 'array' then false
    else jsonb_array_length(elements) > 0
        and not exists (
            select 1
            from jsonb_array_elements(elements) as element
            where jsonb_typeof(element) not in ('number', 'string')
        )
end;

alter table problem_constraints
    add column minimum_subject varchar(200)
        check (minimum_subject ~ '^[A-Za-z_][A-Za-z0-9_]*(\[[i-n]\])*(\.length)?$'),
    add column maximum_subject varchar(200)
        check (maximum_subject ~ '^[A-Za-z_][A-Za-z0-9_]*(\[[i-n]\])*(\.length)?$'),
    add column direction varchar(20) check (direction in ('ascending', 'descending')),
    add column choices jsonb check (choices is null or are_choices(choices)),
    drop constraint problem_constraints_kind_check,
    drop constraint problem_constraints_check3,
    drop constraint problem_constraints_check4,
    add constraint problem_constraints_kind_check check (
        kind in (
            'value', 'length', 'characters', 'nodes', 'depth', 'calls', 'rule',
            'order', 'unique', 'choices', 'search_tree', 'same_lengths'
        )
    ),
    add constraint problem_constraints_kind_minimum_check check (
        num_nonnulls(minimum, minimum_subject)
            = case when kind in ('value', 'length', 'nodes', 'calls') then 1 else 0 end
    ),
    add constraint problem_constraints_kind_maximum_check check (
        num_nonnulls(maximum, maximum_subject)
            = case when kind in ('value', 'length', 'nodes', 'calls', 'depth') then 1 else 0 end
    ),
    add constraint problem_constraints_kind_references_check check (
        kind in ('value', 'length') or num_nonnulls(minimum_subject, maximum_subject) = 0
    ),
    add constraint problem_constraints_kind_direction_check check ((direction is null) = (kind <> 'order')),
    add constraint problem_constraints_kind_choices_check check ((choices is null) = (kind <> 'choices'));
