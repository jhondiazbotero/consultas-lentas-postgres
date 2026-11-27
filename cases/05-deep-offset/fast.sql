SELECT id, customer_id, created_at, total FROM shop.orders WHERE (created_at, id) > (@after_created_at, @after_id) ORDER BY created_at, id LIMIT 50
