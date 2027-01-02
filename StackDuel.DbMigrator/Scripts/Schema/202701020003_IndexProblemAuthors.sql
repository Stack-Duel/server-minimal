create index ix_problems_created_by on problems (created_by, created_at desc) where deleted_at is null;
