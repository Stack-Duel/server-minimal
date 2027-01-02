insert into input_scripts (id, kind, name) values
    ('01a2c900-0000-7000-8003-000000000001', 'check', 'Exactly one pair adds up to a target'),
    ('01a2c900-0000-7000-8003-000000000002', 'generator', 'Target from two of the numbers'),
    ('01a2c900-0000-7000-8003-000000000003', 'check', 'Nothing is taken from an empty stack'),
    ('01a2c900-0000-7000-8003-000000000004', 'generator', 'Push when the stack is empty'),
    ('01a2c900-0000-7000-8003-000000000005', 'check', 'Only one team costs the most')
on conflict do nothing;

insert into input_script_versions (
    id, input_script_id, kind, version_number, language_id, language_version, source_code
) values
    ('01a2c900-0000-7000-8004-000000000001', '01a2c900-0000-7000-8003-000000000001', 'check', 1, 3, '3.14', $code$def is_valid(nums, target):
    seen = {}
    pairs = 0
    for number in nums:
        pairs += seen.get(target - number, 0)
        seen[number] = seen.get(number, 0) + 1
    return pairs == 1
$code$),
    ('01a2c900-0000-7000-8004-000000000002', '01a2c900-0000-7000-8003-000000000002', 'generator', 1, 3, '3.14', $code$def generate(random, nums, target):
    first = random.between(0, len(nums) - 2)
    second = random.between(first + 1, len(nums) - 1)
    return [nums, nums[first] + nums[second]]
$code$),
    ('01a2c900-0000-7000-8004-000000000003', '01a2c900-0000-7000-8003-000000000003', 'check', 1, 3, '3.14', $code$def is_valid(arguments, calls):
    size = 0
    for call in calls:
        if call["method"] == "push":
            size = min(size + 1, arguments[0])
        elif call["method"] in ("pop", "peek"):
            if size == 0:
                return False
            size -= call["method"] == "pop"
    return True
$code$),
    ('01a2c900-0000-7000-8004-000000000004', '01a2c900-0000-7000-8003-000000000004', 'generator', 1, 3, '3.14', $code$def generate(random, arguments, calls):
    size = 0
    made = []
    for call in calls:
        if size == 0 and call["method"] in ("pop", "peek"):
            call = {"method": "push", "arguments": [random.between(-1000, 1000)]}
        if call["method"] == "push":
            size = min(size + 1, arguments[0])
        elif call["method"] == "pop":
            size -= 1
        made.append(call)
    return [arguments, made]
$code$),
    ('01a2c900-0000-7000-8004-000000000005', '01a2c900-0000-7000-8003-000000000005', 'check', 1, 3, '3.14', $code$def cost(employee):
    return employee["salary"] + sum(cost(report) for report in employee["reports"])


def is_valid(employees):
    costs = [cost(employee) for employee in employees]
    return costs.count(max(costs)) == 1
$code$)
on conflict do nothing;

insert into reference_solutions (
    id, problem_version_id, problem_setup_id, version_number, source_code,
    generator_version_id, check_version_id, input_parameters, input_template
)
select
    solutions.id::uuid,
    s.problem_version_id,
    s.id,
    1,
    solutions.code,
    solutions.generator_id::uuid,
    solutions.check_id::uuid,
    solutions.input_parameters::jsonb,
    solutions.input_template
from (values
    ('01a2c900-0000-7000-8005-000000000003', '9e110001-0000-4000-8000-000000000003', null, null, null, null, $code$def goodbye_world(name):
    return f"Goodbye, {name.strip() and name or 'World'}!"
$code$),
    ('01a2c900-0000-7000-8005-000000000004', '9e110001-0000-4000-8000-000000000004', null, null, '[{"name": "first", "type": "integer"}, {"name": "second", "type": "integer"}]', E'{first} {second}\n', $code$first, second = map(int, input().split())
print(first + second)
$code$),
    ('01a2c900-0000-7000-8005-000000000005', '9e110001-0000-4000-8000-000000000005', null, null, null, null, $code$def reverse_list(head):
    reversed_head = None
    while head:
        head.next, reversed_head, head = reversed_head, head, head.next
    return reversed_head
$code$),
    ('01a2c900-0000-7000-8005-000000000006', '9e110001-0000-4000-8000-000000000006', null, null, null, null, $code$def tree_depth(root):
    return 0 if root is None else 1 + max(tree_depth(root.left), tree_depth(root.right))
$code$),
    ('01a2c900-0000-7000-8005-000000000007', '9e110001-0000-4000-8000-000000000007', null, null, null, null, $code$class RunningTotal:
    def __init__(self, start):
        self.total = start

    def add(self, amount):
        self.total += amount

    def current(self):
        return self.total
$code$),
    ('01a2c900-0000-7000-8005-000000000008', '9e110001-0000-4000-8000-000000000008', null, '01a2c900-0000-7000-8004-000000000005', null, null, $code$def most_expensive_team(employees):
    return max(employees, key=lambda employee: employee.total_salary()).name
$code$),
    ('01a2c900-0000-7000-8005-000000000009', '9e110001-0000-4000-8000-000000000009', '01a2c900-0000-7000-8004-000000000002', '01a2c900-0000-7000-8004-000000000001', null, null, $code$def two_sum(nums, target):
    positions = {}
    for position, number in enumerate(nums):
        if target - number in positions:
            return [positions[target - number], position]
        positions[number] = position
$code$),
    ('01a2c900-0000-7000-8005-000000000010', '9e110001-0000-4000-8000-000000000010', '01a2c900-0000-7000-8004-000000000004', '01a2c900-0000-7000-8004-000000000003', null, null, $code$class BoundedStack:
    def __init__(self, capacity):
        self.capacity = capacity
        self.values = []

    def push(self, value):
        if len(self.values) == self.capacity:
            return False
        self.values.append(value)
        return True

    def pop(self):
        return self.values.pop()

    def peek(self):
        return self.values[-1]

    def size(self):
        return len(self.values)
$code$)
) as solutions (id, problem_version_id, generator_id, check_id, input_parameters, input_template, code)
join problem_setups s
    on s.problem_version_id = solutions.problem_version_id::uuid
    and s.language_id = 3
    and s.language_version = '3.14'
    and s.superseded_at is null
on conflict do nothing;
