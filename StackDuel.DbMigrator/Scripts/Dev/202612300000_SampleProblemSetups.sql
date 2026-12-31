insert into problems (id, slug, title, status, question, difficulty, has_unpublished_changes, published_at, created_at) values
    (
        '7a1d0001-0000-4000-8000-000000000004',
        'add-two-numbers',
        'Add Two Numbers',
        2,
        'Read two integers separated by a space from standard input and print their sum on one line. The numbers can be negative, and nothing else should be printed.',
        100,
        false,
        now(),
        now()
    )
on conflict do nothing;

insert into problem_versions (id, problem_id, version_number, question, difficulty) values
    (
        '9e110001-0000-4000-8000-000000000004',
        '7a1d0001-0000-4000-8000-000000000004',
        1,
        'Read two integers separated by a space from standard input and print their sum on one line. The numbers can be negative, and nothing else should be printed.',
        100
    )
on conflict do nothing;

insert into code_signatures (id, test_type, definition) values
    ('01a2c900-0000-7000-8001-000000000001', 'function', '{"parameters": [], "returnType": "string"}')
on conflict do nothing;

insert into test_suites (id, name, test_type) values
    ('01a2c900-0000-7000-8000-000000000001', 'Hello World', 'function')
on conflict do nothing;

insert into test_cases (id, test_suite_id, test_type, position, name, is_sample, input, expected_output) values
    (uuidv7(), '01a2c900-0000-7000-8000-000000000001', 'function', 1, 'Greeting', true, '[]', '"Hello, World!"')
on conflict do nothing;

insert into problem_setups (
    id, problem_version_id, language_id, language_version, version_number, test_type, code_signature_id, entry_point, starter_code
)
select uuidv7(), '9e110001-0000-4000-8000-000000000001', lv.language_id, lv.version, 1, 'function', '01a2c900-0000-7000-8001-000000000001', starters.entry_point, starters.code
from language_versions lv
join (values
    (1, 'helloWorld', $code$function helloWorld() {
  
}
$code$),
    (3, 'hello_world', $code$def hello_world() -> str:
    pass
$code$),
    (4, 'helloWorld', $code$class Solution {
    public String helloWorld() {
        return null;
    }
}
$code$),
    (6, 'helloWorld', $code$class Solution {
public:
    string helloWorld() {
        return "";
    }
};
$code$)
) as starters (language_id, entry_point, code) on starters.language_id = lv.language_id
where lv.is_active
on conflict do nothing;

insert into problem_setup_test_suites (problem_setup_id, test_suite_id, test_type, position)
select id, '01a2c900-0000-7000-8000-000000000001', test_type, 1
from problem_setups
where problem_version_id = '9e110001-0000-4000-8000-000000000001'
on conflict do nothing;

insert into code_signatures (id, test_type, definition) values
    ('01a2c900-0000-7000-8001-000000000002', 'function', '{"parameters": [{"name": "name", "type": "string"}], "returnType": "string"}')
on conflict do nothing;

insert into test_suites (id, name, test_type) values
    ('01a2c900-0000-7000-8000-000000000002', 'Goodbye World', 'function')
on conflict do nothing;

insert into test_cases (id, test_suite_id, test_type, position, name, is_sample, input, expected_output) values
    (uuidv7(), '01a2c900-0000-7000-8000-000000000002', 'function', 1, 'By name', true, '["Ada"]', '"Goodbye, Ada!"'),
    (uuidv7(), '01a2c900-0000-7000-8000-000000000002', 'function', 2, 'Empty name', true, '[""]', '"Goodbye, World!"'),
    (uuidv7(), '01a2c900-0000-7000-8000-000000000002', 'function', 3, 'Only spaces', false, '["   "]', '"Goodbye, World!"')
on conflict do nothing;

insert into problem_setups (
    id, problem_version_id, language_id, language_version, version_number, test_type, code_signature_id, entry_point, starter_code
)
select uuidv7(), '9e110001-0000-4000-8000-000000000003', lv.language_id, lv.version, 1, 'function', '01a2c900-0000-7000-8001-000000000002', starters.entry_point, starters.code
from language_versions lv
join (values
    (1, 'goodbyeWorld', $code$function goodbyeWorld(name) {
  
}
$code$),
    (3, 'goodbye_world', $code$def goodbye_world(name: str) -> str:
    pass
$code$),
    (4, 'goodbyeWorld', $code$class Solution {
    public String goodbyeWorld(String name) {
        return null;
    }
}
$code$),
    (6, 'goodbyeWorld', $code$class Solution {
public:
    string goodbyeWorld(string name) {
        return "";
    }
};
$code$)
) as starters (language_id, entry_point, code) on starters.language_id = lv.language_id
where lv.is_active
on conflict do nothing;

insert into problem_setup_test_suites (problem_setup_id, test_suite_id, test_type, position)
select id, '01a2c900-0000-7000-8000-000000000002', test_type, 1
from problem_setups
where problem_version_id = '9e110001-0000-4000-8000-000000000003'
on conflict do nothing;

insert into test_suites (id, name, test_type) values
    ('01a2c900-0000-7000-8000-000000000003', 'Add Two Numbers', 'stdio')
on conflict do nothing;

insert into test_cases (id, test_suite_id, test_type, position, name, is_sample, input, expected_output) values
    (uuidv7(), '01a2c900-0000-7000-8000-000000000003', 'stdio', 1, 'Small numbers', true, '"2 3\n"', '"5\n"'),
    (uuidv7(), '01a2c900-0000-7000-8000-000000000003', 'stdio', 2, 'Negative number', true, '"-4 1\n"', '"-3\n"'),
    (uuidv7(), '01a2c900-0000-7000-8000-000000000003', 'stdio', 3, 'Large numbers', false, '"1000000 2000000\n"', '"3000000\n"')
on conflict do nothing;

insert into problem_setups (
    id, problem_version_id, language_id, language_version, version_number, test_type, code_signature_id, entry_point, starter_code
)
select uuidv7(), '9e110001-0000-4000-8000-000000000004', lv.language_id, lv.version, 1, 'stdio', null::uuid, starters.entry_point, starters.code
from language_versions lv
join (values
    (1, null, $code$const input = require("fs").readFileSync(0, "utf8");
$code$),
    (3, null, $code$import sys

text = sys.stdin.read()
$code$),
    (4, null, $code$import java.util.Scanner;

public class Main {
    public static void main(String[] args) {
        Scanner input = new Scanner(System.in);
    }
}
$code$),
    (6, null, $code$#include <iostream>

int main() {
    return 0;
}
$code$)
) as starters (language_id, entry_point, code) on starters.language_id = lv.language_id
where lv.is_active
on conflict do nothing;

insert into problem_setup_test_suites (problem_setup_id, test_suite_id, test_type, position)
select id, '01a2c900-0000-7000-8000-000000000003', test_type, 1
from problem_setups
where problem_version_id = '9e110001-0000-4000-8000-000000000004'
on conflict do nothing;

insert into problems (id, slug, title, status, question, difficulty, has_unpublished_changes, published_at, created_at) values
    (
        '7a1d0001-0000-4000-8000-000000000005',
        'reverse-linked-list',
        'Reverse Linked List',
        2,
        'Given the head of a singly linked list, reverse the list and return the new head. An empty list stays empty.',
        300,
        false,
        now(),
        now()
    )
on conflict do nothing;

insert into problem_versions (id, problem_id, version_number, question, difficulty) values
    (
        '9e110001-0000-4000-8000-000000000005',
        '7a1d0001-0000-4000-8000-000000000005',
        1,
        'Given the head of a singly linked list, reverse the list and return the new head. An empty list stays empty.',
        300
    )
on conflict do nothing;

insert into code_signatures (id, test_type, definition) values
    ('01a2c900-0000-7000-8001-000000000005', 'function', '{"parameters": [{"name": "head", "type": "ListNode?"}], "returnType": "ListNode?"}')
on conflict do nothing;

insert into code_signature_types (code_signature_id, name, custom_type_id) values
    ('01a2c900-0000-7000-8001-000000000005', 'ListNode', '01a2c900-0000-7000-8002-000000000001')
on conflict do nothing;

insert into test_suites (id, name, test_type) values
    ('01a2c900-0000-7000-8000-000000000005', 'Reverse Linked List', 'function')
on conflict do nothing;

insert into test_cases (id, test_suite_id, test_type, position, name, is_sample, input, expected_output) values
    (uuidv7(), '01a2c900-0000-7000-8000-000000000005', 'function', 1, 'Three nodes', true, '[[1, 2, 3]]', '[3, 2, 1]'),
    (uuidv7(), '01a2c900-0000-7000-8000-000000000005', 'function', 2, 'Empty list', true, '[[]]', '[]'),
    (uuidv7(), '01a2c900-0000-7000-8000-000000000005', 'function', 3, 'One node', false, '[[7]]', '[7]')
on conflict do nothing;

insert into problem_setups (
    id, problem_version_id, language_id, language_version, version_number, test_type, code_signature_id, entry_point, starter_code
)
select uuidv7(), '9e110001-0000-4000-8000-000000000005', lv.language_id, lv.version, 1, 'function', '01a2c900-0000-7000-8001-000000000005', starters.entry_point, starters.code
from language_versions lv
join (values
    (1, 'reverseList', $code$function reverseList(head) {
  
}
$code$),
    (3, 'reverse_list', $code$def reverse_list(head: ListNode | None) -> ListNode | None:
    pass
$code$),
    (4, 'reverseList', $code$class Solution {
    public ListNode reverseList(ListNode head) {
        return null;
    }
}
$code$),
    (6, 'reverseList', $code$class Solution {
public:
    ListNode* reverseList(ListNode* head) {
        return nullptr;
    }
};
$code$)
) as starters (language_id, entry_point, code) on starters.language_id = lv.language_id
where lv.is_active
on conflict do nothing;

insert into problem_setup_test_suites (problem_setup_id, test_suite_id, test_type, position)
select id, '01a2c900-0000-7000-8000-000000000005', test_type, 1
from problem_setups
where problem_version_id = '9e110001-0000-4000-8000-000000000005'
on conflict do nothing;

insert into problems (id, slug, title, status, question, difficulty, has_unpublished_changes, published_at, created_at) values
    (
        '7a1d0001-0000-4000-8000-000000000006',
        'tree-depth',
        'Tree Depth',
        2,
        'Given the root of a binary tree, return the number of nodes on the longest path from the root down to a leaf. An empty tree has a depth of 0.',
        300,
        false,
        now(),
        now()
    )
on conflict do nothing;

insert into problem_versions (id, problem_id, version_number, question, difficulty) values
    (
        '9e110001-0000-4000-8000-000000000006',
        '7a1d0001-0000-4000-8000-000000000006',
        1,
        'Given the root of a binary tree, return the number of nodes on the longest path from the root down to a leaf. An empty tree has a depth of 0.',
        300
    )
on conflict do nothing;

insert into code_signatures (id, test_type, definition) values
    ('01a2c900-0000-7000-8001-000000000006', 'function', '{"parameters": [{"name": "root", "type": "TreeNode?"}], "returnType": "integer"}')
on conflict do nothing;

insert into code_signature_types (code_signature_id, name, custom_type_id) values
    ('01a2c900-0000-7000-8001-000000000006', 'TreeNode', '01a2c900-0000-7000-8002-000000000002')
on conflict do nothing;

insert into test_suites (id, name, test_type) values
    ('01a2c900-0000-7000-8000-000000000006', 'Tree Depth', 'function')
on conflict do nothing;

insert into test_cases (id, test_suite_id, test_type, position, name, is_sample, input, expected_output) values
    (uuidv7(), '01a2c900-0000-7000-8000-000000000006', 'function', 1, 'Uneven tree', true, '[[3, 9, 20, null, null, 15, 7]]', '3'),
    (uuidv7(), '01a2c900-0000-7000-8000-000000000006', 'function', 2, 'Empty tree', true, '[[]]', '0'),
    (uuidv7(), '01a2c900-0000-7000-8000-000000000006', 'function', 3, 'Only right children', false, '[[1, null, 2, null, 3]]', '3')
on conflict do nothing;

insert into problem_setups (
    id, problem_version_id, language_id, language_version, version_number, test_type, code_signature_id, entry_point, starter_code
)
select uuidv7(), '9e110001-0000-4000-8000-000000000006', lv.language_id, lv.version, 1, 'function', '01a2c900-0000-7000-8001-000000000006', starters.entry_point, starters.code
from language_versions lv
join (values
    (1, 'treeDepth', $code$function treeDepth(root) {
  
}
$code$),
    (3, 'tree_depth', $code$def tree_depth(root: TreeNode | None) -> int:
    pass
$code$),
    (4, 'treeDepth', $code$class Solution {
    public int treeDepth(TreeNode root) {
        return 0;
    }
}
$code$),
    (6, 'treeDepth', $code$class Solution {
public:
    int treeDepth(TreeNode* root) {
        return 0;
    }
};
$code$)
) as starters (language_id, entry_point, code) on starters.language_id = lv.language_id
where lv.is_active
on conflict do nothing;

insert into problem_setup_test_suites (problem_setup_id, test_suite_id, test_type, position)
select id, '01a2c900-0000-7000-8000-000000000006', test_type, 1
from problem_setups
where problem_version_id = '9e110001-0000-4000-8000-000000000006'
on conflict do nothing;

insert into problems (id, slug, title, status, question, difficulty, has_unpublished_changes, published_at, created_at) values
    (
        '7a1d0001-0000-4000-8000-000000000007',
        'running-total',
        'Running Total',
        2,
        'Design a RunningTotal class. It starts from a given number, add(amount) adds to the total, and current() returns the total so far.',
        200,
        false,
        now(),
        now()
    )
on conflict do nothing;

insert into problem_versions (id, problem_id, version_number, question, difficulty) values
    (
        '9e110001-0000-4000-8000-000000000007',
        '7a1d0001-0000-4000-8000-000000000007',
        1,
        'Design a RunningTotal class. It starts from a given number, add(amount) adds to the total, and current() returns the total so far.',
        200
    )
on conflict do nothing;

insert into code_signatures (id, test_type, definition) values
    ('01a2c900-0000-7000-8001-000000000007', 'class', '{"parameters": [{"name": "start", "type": "integer"}], "methods": [{"name": "add", "parameters": [{"name": "amount", "type": "integer"}], "returnType": "void"}, {"name": "current", "parameters": [], "returnType": "integer"}]}')
on conflict do nothing;

insert into test_suites (id, name, test_type) values
    ('01a2c900-0000-7000-8000-000000000007', 'Running Total', 'class')
on conflict do nothing;

insert into test_cases (id, test_suite_id, test_type, position, name, is_sample, input, expected_output) values
    (uuidv7(), '01a2c900-0000-7000-8000-000000000007', 'class', 1, 'Adds up', true, '{"arguments": [10], "calls": [{"method": "add", "arguments": [5]}, {"method": "current", "arguments": []}]}', '[null, 15]'),
    (uuidv7(), '01a2c900-0000-7000-8000-000000000007', 'class', 2, 'Negative amounts', false, '{"arguments": [0], "calls": [{"method": "add", "arguments": [-3]}, {"method": "add", "arguments": [1]}, {"method": "current", "arguments": []}]}', '[null, null, -2]')
on conflict do nothing;

insert into problem_setups (
    id, problem_version_id, language_id, language_version, version_number, test_type, code_signature_id, entry_point, starter_code
)
select uuidv7(), '9e110001-0000-4000-8000-000000000007', lv.language_id, lv.version, 1, 'class', '01a2c900-0000-7000-8001-000000000007', starters.entry_point, starters.code
from language_versions lv
join (values
    (1, 'RunningTotal', $code$class RunningTotal {
  constructor(start) {}

  add(amount) {}

  current() {}
}
$code$),
    (3, 'RunningTotal', $code$class RunningTotal:
    def __init__(self, start: int):
        pass

    def add(self, amount: int) -> None:
        pass

    def current(self) -> int:
        pass
$code$),
    (4, 'RunningTotal', $code$class RunningTotal {
    public RunningTotal(int start) {
    }

    public void add(int amount) {
    }

    public int current() {
        return 0;
    }
}
$code$),
    (6, 'RunningTotal', $code$class RunningTotal {
public:
    RunningTotal(int start) {
    }

    void add(int amount) {
    }

    int current() {
        return 0;
    }
};
$code$)
) as starters (language_id, entry_point, code) on starters.language_id = lv.language_id
where lv.is_active
on conflict do nothing;

insert into problem_setup_test_suites (problem_setup_id, test_suite_id, test_type, position)
select id, '01a2c900-0000-7000-8000-000000000007', test_type, 1
from problem_setups
where problem_version_id = '9e110001-0000-4000-8000-000000000007'
on conflict do nothing;

insert into problems (id, slug, title, status, question, difficulty, has_unpublished_changes, published_at, created_at) values
    (
        '7a1d0001-0000-4000-8000-000000000008',
        'most-expensive-team',
        'Most Expensive Team',
        2,
        'Given a list of employees, return the name of the one whose team costs the most. An employee has a name, a salary and direct reports, and totalSalary() (total_salary() in Python) returns the salary of the employee plus everyone below them. The list has at least one employee, and the highest total is unique.',
        250,
        false,
        now(),
        now()
    )
on conflict do nothing;

insert into problem_versions (id, problem_id, version_number, question, difficulty) values
    (
        '9e110001-0000-4000-8000-000000000008',
        '7a1d0001-0000-4000-8000-000000000008',
        1,
        'Given a list of employees, return the name of the one whose team costs the most. An employee has a name, a salary and direct reports, and totalSalary() (total_salary() in Python) returns the salary of the employee plus everyone below them. The list has at least one employee, and the highest total is unique.',
        250
    )
on conflict do nothing;

insert into custom_types (id, name, description, encoding, fields, methods) values
    (
        '01a2c900-0000-7000-8002-000000000008',
        'Employee',
        'A person with a salary and the people who report to them.',
        'Properties',
        '[{"name": "name", "type": "string"}, {"name": "salary", "type": "integer"}, {"name": "reports", "type": "Employee[]"}]',
        '[{"name": "totalSalary", "parameters": [], "returnType": "integer"}]'
    )
on conflict do nothing;

insert into custom_type_sources (id, custom_type_id, language_id, source_code) values
    (uuidv7(), '01a2c900-0000-7000-8002-000000000008', 1, $code$class Employee {
  constructor(name, salary, reports) {
    this.name = name;
    this.salary = salary;
    this.reports = reports;
  }

  totalSalary() {
    return this.reports.reduce((total, report) => total + report.totalSalary(), this.salary);
  }
}
$code$),
    (uuidv7(), '01a2c900-0000-7000-8002-000000000008', 3, $code$class Employee:
    def __init__(self, name: str, salary: int, reports: "list[Employee]"):
        self.name = name
        self.salary = salary
        self.reports = reports

    def total_salary(self) -> int:
        return self.salary + sum(report.total_salary() for report in self.reports)
$code$),
    (uuidv7(), '01a2c900-0000-7000-8002-000000000008', 4, $code$class Employee {
    String name;
    int salary;
    Employee[] reports;

    Employee(String name, int salary, Employee[] reports) {
        this.name = name;
        this.salary = salary;
        this.reports = reports;
    }

    int totalSalary() {
        int total = salary;
        for (Employee report : reports) {
            total += report.totalSalary();
        }
        return total;
    }
}
$code$),
    (uuidv7(), '01a2c900-0000-7000-8002-000000000008', 6, $code$struct Employee {
    std::string name;
    int salary;
    std::vector<Employee*> reports;

    Employee(std::string name, int salary, std::vector<Employee*> reports)
        : name(name), salary(salary), reports(reports) {}

    int totalSalary() {
        int total = salary;
        for (Employee* report : reports) {
            total += report->totalSalary();
        }
        return total;
    }
};
$code$)
on conflict do nothing;

insert into code_signatures (id, test_type, definition) values
    ('01a2c900-0000-7000-8001-000000000008', 'function', '{"parameters": [{"name": "employees", "type": "Employee[]"}], "returnType": "string"}')
on conflict do nothing;

insert into code_signature_types (code_signature_id, name, custom_type_id) values
    ('01a2c900-0000-7000-8001-000000000008', 'Employee', '01a2c900-0000-7000-8002-000000000008')
on conflict do nothing;

insert into test_suites (id, name, test_type) values
    ('01a2c900-0000-7000-8000-000000000008', 'Most Expensive Team', 'function')
on conflict do nothing;

insert into test_cases (id, test_suite_id, test_type, position, name, is_sample, input, expected_output) values
    (uuidv7(), '01a2c900-0000-7000-8000-000000000008', 'function', 1, 'Bigger team', true, '[[{"name": "Ada", "salary": 100, "reports": [{"name": "Lin", "salary": 50, "reports": []}]}, {"name": "Grace", "salary": 120, "reports": []}]]', '"Ada"'),
    (uuidv7(), '01a2c900-0000-7000-8000-000000000008', 'function', 2, 'One employee', true, '[[{"name": "Ada", "salary": 10, "reports": []}]]', '"Ada"'),
    (uuidv7(), '01a2c900-0000-7000-8000-000000000008', 'function', 3, 'Deep team', false, '[[{"name": "Ada", "salary": 90, "reports": []}, {"name": "Grace", "salary": 10, "reports": [{"name": "Lin", "salary": 20, "reports": [{"name": "Sam", "salary": 70, "reports": []}]}]}]]', '"Grace"')
on conflict do nothing;

insert into problem_setups (
    id, problem_version_id, language_id, language_version, version_number, test_type, code_signature_id, entry_point, starter_code
)
select uuidv7(), '9e110001-0000-4000-8000-000000000008', lv.language_id, lv.version, 1, 'function', '01a2c900-0000-7000-8001-000000000008', starters.entry_point, starters.code
from language_versions lv
join (values
    (1, 'mostExpensiveTeam', $code$function mostExpensiveTeam(employees) {
  
}
$code$),
    (3, 'most_expensive_team', $code$def most_expensive_team(employees: list[Employee]) -> str:
    pass
$code$),
    (4, 'mostExpensiveTeam', $code$class Solution {
    public String mostExpensiveTeam(Employee[] employees) {
        return null;
    }
}
$code$),
    (6, 'mostExpensiveTeam', $code$class Solution {
public:
    string mostExpensiveTeam(vector<Employee*> employees) {
        return "";
    }
};
$code$)
) as starters (language_id, entry_point, code) on starters.language_id = lv.language_id
where lv.is_active
on conflict do nothing;

insert into problem_setup_test_suites (problem_setup_id, test_suite_id, test_type, position)
select id, '01a2c900-0000-7000-8000-000000000008', test_type, 1
from problem_setups
where problem_version_id = '9e110001-0000-4000-8000-000000000008'
on conflict do nothing;

insert into problem_setup_type_sources (problem_setup_id, custom_type_id, language_id, custom_type_source_id)
select s.id, source.custom_type_id, s.language_id, source.id
from problem_setups s
join custom_type_sources source on source.language_id = s.language_id and source.custom_type_id = '01a2c900-0000-7000-8002-000000000008'
where s.problem_version_id = '9e110001-0000-4000-8000-000000000008'
on conflict do nothing;
