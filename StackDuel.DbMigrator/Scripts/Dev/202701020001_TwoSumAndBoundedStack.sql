insert into problems (id, slug, title, status, question, difficulty, has_unpublished_changes, published_at, created_at) values
    (
        '7a1d0001-0000-4000-8000-000000000009',
        'two-sum',
        'Two Sum',
        2,
        'Given a list of numbers and a target, return the positions of the two numbers that add up to the target, with the smaller position first. Positions start at 0, and the same position cannot be used twice.',
        200,
        false,
        now(),
        now()
    )
on conflict do nothing;

insert into problem_versions (id, problem_id, version_number, question, difficulty) values
    (
        '9e110001-0000-4000-8000-000000000009',
        '7a1d0001-0000-4000-8000-000000000009',
        1,
        'Given a list of numbers and a target, return the positions of the two numbers that add up to the target, with the smaller position first. Positions start at 0, and the same position cannot be used twice.',
        200
    )
on conflict do nothing;

insert into problem_constraints (
    problem_version_id, position, kind, subject, minimum, maximum, characters, description
) values
    ('9e110001-0000-4000-8000-000000000009', 1, 'length', 'nums', 2, 50, null, null),
    ('9e110001-0000-4000-8000-000000000009', 2, 'value', 'nums[i]', -1000, 1000, null, null),
    ('9e110001-0000-4000-8000-000000000009', 3, 'value', 'target', -2000, 2000, null, null),
    ('9e110001-0000-4000-8000-000000000009', 4, 'rule', null, null, null, null, 'Exactly one pair of numbers adds up to `target`.')
on conflict do nothing;

insert into code_signatures (id, test_type, definition) values
    ('01a2c900-0000-7000-8001-000000000009', 'function', '{"parameters": [{"name": "nums", "type": "integer[]"}, {"name": "target", "type": "integer"}], "returnType": "integer[]"}')
on conflict do nothing;

insert into test_suites (id, name, test_type) values
    ('01a2c900-0000-7000-8000-000000000009', 'Two Sum', 'function')
on conflict do nothing;

insert into test_cases (id, test_suite_id, test_type, position, name, is_sample, input, expected_output) values
    (uuidv7(), '01a2c900-0000-7000-8000-000000000009', 'function', 1, 'First two', true, '[[2, 7, 11, 15], 9]', '[0, 1]'),
    (uuidv7(), '01a2c900-0000-7000-8000-000000000009', 'function', 2, 'Same number twice', true, '[[3, 3], 6]', '[0, 1]'),
    (uuidv7(), '01a2c900-0000-7000-8000-000000000009', 'function', 3, 'Negative numbers', false, '[[-5, 4, 9, 1], -4]', '[0, 3]')
on conflict do nothing;

insert into problem_setups (
    id, problem_version_id, language_id, language_version, version_number, test_type, code_signature_id, entry_point, starter_code
)
select uuidv7(), '9e110001-0000-4000-8000-000000000009', lv.language_id, lv.version, 1, 'function', '01a2c900-0000-7000-8001-000000000009', starters.entry_point, starters.code
from language_versions lv
join (values
    (1, 'twoSum', $code$function twoSum(nums, target) {
  
}
$code$),
    (3, 'two_sum', $code$def two_sum(nums: list[int], target: int) -> list[int]:
    pass
$code$),
    (4, 'twoSum', $code$class Solution {
    public int[] twoSum(int[] nums, int target) {
        return null;
    }
}
$code$),
    (6, 'twoSum', $code$class Solution {
public:
    vector<int> twoSum(vector<int> nums, int target) {
        return {};
    }
};
$code$)
) as starters (language_id, entry_point, code) on starters.language_id = lv.language_id
where lv.is_active
on conflict do nothing;

insert into problem_setup_test_suites (problem_setup_id, test_suite_id, test_type, position)
select id, '01a2c900-0000-7000-8000-000000000009', test_type, 1
from problem_setups
where problem_version_id = '9e110001-0000-4000-8000-000000000009'
on conflict do nothing;

insert into problems (id, slug, title, status, question, difficulty, has_unpublished_changes, published_at, created_at) values
    (
        '7a1d0001-0000-4000-8000-000000000010',
        'bounded-stack',
        'Bounded Stack',
        2,
        'Design a BoundedStack class that holds at most capacity numbers. push(value) adds a number and returns true, or returns false and changes nothing when the stack is full. pop() removes the newest number and returns it, peek() returns it without removing it, and size() returns how many numbers the stack holds.',
        300,
        false,
        now(),
        now()
    )
on conflict do nothing;

insert into problem_versions (id, problem_id, version_number, question, difficulty) values
    (
        '9e110001-0000-4000-8000-000000000010',
        '7a1d0001-0000-4000-8000-000000000010',
        1,
        'Design a BoundedStack class that holds at most capacity numbers. push(value) adds a number and returns true, or returns false and changes nothing when the stack is full. pop() removes the newest number and returns it, peek() returns it without removing it, and size() returns how many numbers the stack holds.',
        300
    )
on conflict do nothing;

insert into problem_constraints (
    problem_version_id, position, kind, subject, minimum, maximum, characters, description
) values
    ('9e110001-0000-4000-8000-000000000010', 1, 'value', 'capacity', 1, 10, null, null),
    ('9e110001-0000-4000-8000-000000000010', 2, 'value', 'value', -1000, 1000, null, null),
    ('9e110001-0000-4000-8000-000000000010', 3, 'calls', null, 1, 30, null, null),
    ('9e110001-0000-4000-8000-000000000010', 4, 'rule', null, null, null, null, '`pop` and `peek` are only called when the stack holds a number.')
on conflict do nothing;

insert into code_signatures (id, test_type, definition) values
    ('01a2c900-0000-7000-8001-000000000010', 'class', '{"parameters": [{"name": "capacity", "type": "integer"}], "methods": [{"name": "push", "parameters": [{"name": "value", "type": "integer"}], "returnType": "boolean"}, {"name": "pop", "parameters": [], "returnType": "integer"}, {"name": "peek", "parameters": [], "returnType": "integer"}, {"name": "size", "parameters": [], "returnType": "integer"}]}')
on conflict do nothing;

insert into test_suites (id, name, test_type) values
    ('01a2c900-0000-7000-8000-000000000010', 'Bounded Stack', 'class')
on conflict do nothing;

insert into test_cases (id, test_suite_id, test_type, position, name, is_sample, input, expected_output) values
    (uuidv7(), '01a2c900-0000-7000-8000-000000000010', 'class', 1, 'Push and pop', true, '{"arguments": [2], "calls": [{"method": "push", "arguments": [5]}, {"method": "peek", "arguments": []}, {"method": "pop", "arguments": []}, {"method": "size", "arguments": []}]}', '[true, 5, 5, 0]'),
    (uuidv7(), '01a2c900-0000-7000-8000-000000000010', 'class', 2, 'Full stack', false, '{"arguments": [1], "calls": [{"method": "push", "arguments": [5]}, {"method": "push", "arguments": [6]}, {"method": "pop", "arguments": []}]}', '[true, false, 5]')
on conflict do nothing;

insert into problem_setups (
    id, problem_version_id, language_id, language_version, version_number, test_type, code_signature_id, entry_point, starter_code
)
select uuidv7(), '9e110001-0000-4000-8000-000000000010', lv.language_id, lv.version, 1, 'class', '01a2c900-0000-7000-8001-000000000010', starters.entry_point, starters.code
from language_versions lv
join (values
    (1, 'BoundedStack', $code$class BoundedStack {
  constructor(capacity) {
    
  }

  push(value) {
    
  }

  pop() {
    
  }

  peek() {
    
  }

  size() {
    
  }
}
$code$),
    (3, 'BoundedStack', $code$class BoundedStack:
    def __init__(self, capacity: int):
        pass

    def push(self, value: int) -> bool:
        pass

    def pop(self) -> int:
        pass

    def peek(self) -> int:
        pass

    def size(self) -> int:
        pass
$code$),
    (4, 'BoundedStack', $code$class BoundedStack {
    public BoundedStack(int capacity) {
    }

    public boolean push(int value) {
        return false;
    }

    public int pop() {
        return 0;
    }

    public int peek() {
        return 0;
    }

    public int size() {
        return 0;
    }
}
$code$),
    (6, 'BoundedStack', $code$class BoundedStack {
public:
    BoundedStack(int capacity) {
    }

    bool push(int value) {
        return false;
    }

    int pop() {
        return 0;
    }

    int peek() {
        return 0;
    }

    int size() {
        return 0;
    }
};
$code$)
) as starters (language_id, entry_point, code) on starters.language_id = lv.language_id
where lv.is_active
on conflict do nothing;

insert into problem_setup_test_suites (problem_setup_id, test_suite_id, test_type, position)
select id, '01a2c900-0000-7000-8000-000000000010', test_type, 1
from problem_setups
where problem_version_id = '9e110001-0000-4000-8000-000000000010'
on conflict do nothing;

insert into problem_tags (problem_id, tag_id) values
    ('7a1d0001-0000-4000-8000-000000000009', '3f1b6a10-0000-4000-8000-000000000003')
on conflict do nothing;
