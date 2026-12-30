insert into groups (id, name)
values
    ('01a2c95c-e7ef-791f-8544-e1aad6b094c6', 'default-user'),
    ('01a2c95c-e7f0-7dd6-9dfb-dd1f637536fc', 'admin')
on conflict (id) do update
set name = excluded.name;

insert into roles (id, name)
values
    ('01a2c95c-e7f1-7c9e-98ba-30dc78de734a', 'default-user'),
    ('01a2c95c-e7f2-7c4a-a570-31f9099a7182', 'admin')
on conflict (id) do update
set name = excluded.name;

insert into permissions (id, code, description)
values ('01a2c95c-e7f3-79a5-82fe-deeb8da1690d', 'submission:create', 'Allows submitting code')
on conflict (id) do update
set code = excluded.code,
    description = excluded.description;

insert into group_roles (group_id, role_id)
select groups.id, roles.id
from groups
join roles on roles.name = groups.name
where groups.name in ('default-user', 'admin')
on conflict do nothing;

insert into role_permissions (role_id, permission_id)
select roles.id, permissions.id
from roles
join permissions on permissions.code = 'submission:create'
where roles.name = 'default-user'
on conflict do nothing;
