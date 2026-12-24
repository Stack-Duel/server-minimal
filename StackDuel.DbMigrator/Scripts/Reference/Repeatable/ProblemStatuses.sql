insert into problem_statuses (id, name, description)
values
    (1, 'Draft', 'Being authored. Not visible in the catalogue.'),
    (2, 'Published', 'Live in the catalogue and playable.'),
    (3, 'Archived', 'Withdrawn from the catalogue, kept for history.'),
    (4, 'Pending', 'Submitted for validation and awaiting a verdict.'),
    (5, 'Failed', 'Validation rejected the problem. The author can resubmit.')
on conflict (id) do update
set name = excluded.name,
    description = excluded.description;
