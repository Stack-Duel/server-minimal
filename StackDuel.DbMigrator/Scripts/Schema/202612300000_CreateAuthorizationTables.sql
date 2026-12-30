create table groups (
    id uuid primary key,
    name varchar(200) not null
);

create unique index ux_groups_name_lower on groups (lower(name));

create table roles (
    id uuid primary key,
    name varchar(200) not null
);

create unique index ux_roles_name_lower on roles (lower(name));

create table permissions (
    id uuid primary key,
    code varchar(100) not null check (code ~ '^[a-z0-9]+(-[a-z0-9]+)*(:[a-z0-9]+(-[a-z0-9]+)*)+$'),
    description varchar(500) not null
);

create unique index ux_permissions_code on permissions (code);

create table group_roles (
    group_id uuid not null references groups (id) on delete cascade,
    role_id uuid not null references roles (id) on delete cascade,
    primary key (group_id, role_id)
);

create index ix_group_roles_role_id on group_roles (role_id);

create table role_permissions (
    role_id uuid not null references roles (id) on delete cascade,
    permission_id uuid not null references permissions (id),
    primary key (role_id, permission_id)
);

create index ix_role_permissions_permission_id on role_permissions (permission_id);

create table user_groups (
    user_id uuid not null references users (id) on delete cascade,
    group_id uuid not null references groups (id) on delete cascade,
    primary key (user_id, group_id)
);

create index ix_user_groups_group_id on user_groups (group_id);
