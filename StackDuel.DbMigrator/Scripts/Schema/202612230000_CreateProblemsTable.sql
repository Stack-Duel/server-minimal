create table problem_statuses (
    id smallint primary key,
    name varchar(60) not null,
    description varchar(200) not null
);

create unique index ux_problem_statuses_name_lower on problem_statuses (lower(name));

create table problems (
    id uuid primary key,
    slug varchar(200) not null,
    title varchar(200) not null,
    status smallint not null references problem_statuses (id),
    question varchar(10000) not null,
    difficulty integer not null check (difficulty between 0 and 4000),
    has_unpublished_changes boolean not null default false,
    published_at timestamptz,
    created_at timestamptz not null default now(),
    created_by uuid references users (id),
    updated_at timestamptz,
    updated_by uuid references users (id),
    deleted_at timestamptz,
    deleted_by uuid references users (id)
);

create unique index ux_problems_slug_lower on problems (lower(slug));

create index ix_problems_published on problems (status, published_at desc) where deleted_at is null;

create index ix_problems_published_title on problems (status, title) where deleted_at is null;

create table problem_versions (
    id uuid primary key,
    problem_id uuid not null references problems (id) on delete cascade,
    version_number integer not null check (version_number >= 1),
    question varchar(10000) not null,
    difficulty integer not null check (difficulty between 0 and 4000),
    published_at timestamptz not null default now(),
    published_by uuid references users (id),
    superseded_at timestamptz
);

create unique index ux_problem_versions_number on problem_versions (problem_id, version_number);

create unique index ux_problem_versions_current on problem_versions (problem_id) where superseded_at is null;

create table tags (
    id uuid primary key,
    name varchar(50) not null check (name ~ '^[a-z0-9]+([-_][a-z0-9]+)*$'),
    created_at timestamptz not null default now(),
    created_by uuid references users (id),
    updated_at timestamptz,
    updated_by uuid references users (id)
);

create unique index ux_tags_name on tags (name);

create table problem_tags (
    problem_id uuid not null references problems (id) on delete cascade,
    tag_id uuid not null references tags (id) on delete cascade,
    created_at timestamptz not null default now(),
    created_by uuid references users (id),
    primary key (problem_id, tag_id)
);

create index ix_problem_tags_tag_id on problem_tags (tag_id);
