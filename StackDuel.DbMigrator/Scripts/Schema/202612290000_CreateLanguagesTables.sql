create table languages (
    id smallint primary key,
    slug varchar(30) not null check (slug ~ '^[a-z0-9]+(-[a-z0-9]+)*$'),
    name varchar(50) not null,
    is_active boolean not null default true
);

create unique index ux_languages_slug on languages (slug);

create unique index ux_languages_name_lower on languages (lower(name));

create table user_languages (
    user_id uuid not null references users (id) on delete cascade,
    language_id smallint not null references languages (id),
    position smallint not null check (position >= 1),
    primary key (user_id, language_id)
);

create unique index ux_user_languages_position on user_languages (user_id, position);
