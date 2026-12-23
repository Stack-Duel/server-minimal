create table users (
    id uuid primary key,
    sub varchar(255) not null,
    username varchar(20) not null,
    bio varchar(500),
    image_url varchar(2048),
    tenant varchar(64),
    username_last_changed_at timestamptz,
    created_at timestamptz not null default now(),
    setup_completed_at timestamptz,
    is_private boolean not null default false
);

create unique index ux_users_sub on users (sub);

create unique index ux_users_username_lower on users (lower(username));
