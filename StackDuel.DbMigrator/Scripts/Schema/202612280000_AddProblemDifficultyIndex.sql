create index ix_problem_versions_current_difficulty on problem_versions (difficulty, problem_id) where superseded_at is null;
