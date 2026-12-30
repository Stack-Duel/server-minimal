insert into groups (id, name)
values
    ('5c0e0001-0000-4000-8000-000000000001', 'default-user'),
    ('5c0e0001-0000-4000-8000-000000000002', 'admin')
on conflict (id) do update
set name = excluded.name;

insert into roles (id, name)
values
    ('5c0e0002-0000-4000-8000-000000000001', 'default-user'),
    ('5c0e0002-0000-4000-8000-000000000002', 'admin')
on conflict (id) do update
set name = excluded.name;

insert into permissions (id, code, description)
values
    ('5c0e0003-0000-4000-8000-000000000001', 'submission:create', 'Allows creating code submissions'),
    ('5c0e0003-0000-4000-8000-000000000002', 'submission:view', 'Allows viewing code submissions'),
    ('5c0e0003-0000-4000-8000-000000000003', 'game:solo-rush:play', 'Allows playing Solo Rush mode'),
    ('5c0e0003-0000-4000-8000-000000000004', 'game:duel:play', 'Allows playing Duel mode'),
    ('5c0e0003-0000-4000-8000-000000000005', 'game:ffa:play', 'Allows playing FFA mode'),
    ('5c0e0003-0000-4000-8000-000000000006', 'feedback:create', 'Allows submitting product feedback'),
    ('5c0e0003-0000-4000-8000-000000000007', 'problem:read:admin', 'Allows viewing admin-only problem data'),
    ('5c0e0003-0000-4000-8000-000000000008', 'problem:create:admin', 'Allows creating and authoring problems in the admin panel'),
    ('5c0e0003-0000-4000-8000-000000000009', 'problem:update:admin', 'Allows updating problems in the admin panel'),
    ('5c0e0003-0000-4000-8000-000000000010', 'problem:submit:admin', 'Allows submitting an authored problem for validation'),
    ('5c0e0003-0000-4000-8000-000000000011', 'problem-required-language:manage:admin', 'Allows managing the languages required for new problems'),
    ('5c0e0003-0000-4000-8000-000000000012', 'user:read:admin', 'Allows viewing users in the admin panel'),
    ('5c0e0003-0000-4000-8000-000000000013', 'user:groups:update:admin', 'Allows updating a user''s group memberships in the admin panel'),
    ('5c0e0003-0000-4000-8000-000000000014', 'submission:read:admin', 'Allows viewing submissions in the admin panel'),
    ('5c0e0003-0000-4000-8000-000000000015', 'feedback:read:admin', 'Allows viewing feedback in the admin panel'),
    ('5c0e0003-0000-4000-8000-000000000016', 'feedback:update:admin', 'Allows updating feedback status in the admin panel'),
    ('5c0e0003-0000-4000-8000-000000000017', 'dashboard:read:admin', 'Allows viewing the admin dashboard overview'),
    ('5c0e0003-0000-4000-8000-000000000018', 'games:read:admin', 'Allows viewing games in the admin panel'),
    ('5c0e0003-0000-4000-8000-000000000019', 'feature-flag:manage:admin', 'Allows managing feature flags in the admin panel'),
    ('5c0e0003-0000-4000-8000-000000000020', 'campaign:read:admin', 'Allows viewing campaigns in the admin panel'),
    ('5c0e0003-0000-4000-8000-000000000021', 'campaign:manage:admin', 'Allows creating and editing campaigns in the admin panel'),
    ('5c0e0003-0000-4000-8000-000000000022', 'audit-log:read:admin', 'Allows viewing the admin audit log')
on conflict (id) do update
set code = excluded.code,
    description = excluded.description;

insert into group_roles (group_id, role_id)
select groups.id, roles.id
from groups
join roles on roles.name = groups.name
where groups.name in ('default-user', 'admin')
on conflict do nothing;

with granted (role_name, codes) as (
    values
        ('default-user', array[
            'submission:create',
            'submission:view',
            'game:solo-rush:play',
            'game:duel:play',
            'game:ffa:play',
            'feedback:create'
        ]),
        ('admin', array[
            'problem:read:admin',
            'problem:create:admin',
            'problem:update:admin',
            'problem:submit:admin',
            'problem-required-language:manage:admin',
            'user:read:admin',
            'user:groups:update:admin',
            'submission:read:admin',
            'feedback:read:admin',
            'feedback:update:admin',
            'dashboard:read:admin',
            'games:read:admin',
            'feature-flag:manage:admin',
            'campaign:read:admin',
            'campaign:manage:admin',
            'audit-log:read:admin'
        ])
)
insert into role_permissions (role_id, permission_id)
select roles.id, permissions.id
from granted
join roles on roles.name = granted.role_name
join permissions on permissions.code = any(granted.codes)
on conflict do nothing;
