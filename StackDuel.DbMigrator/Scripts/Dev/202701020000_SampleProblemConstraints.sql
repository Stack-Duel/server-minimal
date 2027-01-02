insert into problem_constraints (
    problem_version_id, position, kind, subject, minimum, maximum, characters, description
) values
    ('9e110001-0000-4000-8000-000000000003', 1, 'length', 'name', 0, 30, null, null),
    ('9e110001-0000-4000-8000-000000000003', 2, 'characters', 'name', null, null, 'letters_and_spaces', null),
    ('9e110001-0000-4000-8000-000000000004', 1, 'value', 'first', -10000000, 10000000, null, null),
    ('9e110001-0000-4000-8000-000000000004', 2, 'value', 'second', -10000000, 10000000, null, null),
    ('9e110001-0000-4000-8000-000000000005', 1, 'nodes', 'head', 0, 50, null, null),
    ('9e110001-0000-4000-8000-000000000005', 2, 'value', 'ListNode.val', -1000, 1000, null, null),
    ('9e110001-0000-4000-8000-000000000006', 1, 'nodes', 'root', 0, 50, null, null),
    ('9e110001-0000-4000-8000-000000000006', 2, 'value', 'TreeNode.val', -1000, 1000, null, null),
    ('9e110001-0000-4000-8000-000000000007', 1, 'value', 'start', -1000, 1000, null, null),
    ('9e110001-0000-4000-8000-000000000007', 2, 'value', 'amount', -1000, 1000, null, null),
    ('9e110001-0000-4000-8000-000000000007', 3, 'calls', null, 1, 20, null, null),
    ('9e110001-0000-4000-8000-000000000008', 1, 'length', 'employees', 1, 10, null, null),
    ('9e110001-0000-4000-8000-000000000008', 2, 'length', 'Employee.name', 1, 10, null, null),
    ('9e110001-0000-4000-8000-000000000008', 3, 'characters', 'Employee.name', null, null, 'letters', null),
    ('9e110001-0000-4000-8000-000000000008', 4, 'value', 'Employee.salary', 1, 1000, null, null),
    ('9e110001-0000-4000-8000-000000000008', 5, 'length', 'Employee.reports', 0, 3, null, null),
    ('9e110001-0000-4000-8000-000000000008', 6, 'depth', 'Employee', null, 4, null, null),
    ('9e110001-0000-4000-8000-000000000008', 7, 'rule', null, null, null, null, 'Exactly one employee has the most expensive team.')
on conflict do nothing;
