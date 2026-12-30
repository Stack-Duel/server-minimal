create table audit_log_entries (
    id uuid primary key,
    actor_user_id uuid,
    actor_username varchar(256) not null,
    action varchar(128) not null,
    target_type varchar(64),
    target_id varchar(128),
    details_json jsonb,
    created_at timestamptz not null default now()
);

create index ix_audit_log_entries_created_at on audit_log_entries (created_at desc);

create index ix_audit_log_entries_actor_user_id on audit_log_entries (actor_user_id);
