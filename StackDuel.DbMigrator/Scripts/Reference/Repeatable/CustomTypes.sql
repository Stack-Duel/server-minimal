insert into custom_types (id, name, description, encoding, fields) values
    (
        '01a2c900-0000-7000-8002-000000000001',
        'ListNode',
        'A node of a singly linked list of integers.',
        'LinkedList',
        '[{"name": "val", "type": "integer"}, {"name": "next", "type": "ListNode?"}]'
    ),
    (
        '01a2c900-0000-7000-8002-000000000002',
        'TreeNode',
        'A node of a binary tree of integers.',
        'BinaryTree',
        '[{"name": "val", "type": "integer"}, {"name": "left", "type": "TreeNode?"}, {"name": "right", "type": "TreeNode?"}]'
    )
on conflict (id) do nothing;
