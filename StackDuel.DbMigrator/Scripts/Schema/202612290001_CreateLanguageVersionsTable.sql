create table language_versions (
    language_id smallint not null references languages (id) on delete cascade,
    version varchar(20) not null check (version ~ '^(0|[1-9][0-9]{0,8})(\.(0|[1-9][0-9]{0,8}))*$'),
    primary key (language_id, version)
);
