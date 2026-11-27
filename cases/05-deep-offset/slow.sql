SELECT id, customer_id, created_at, total FROM shop.orders ORDER BY created_at, id LIMIT 50 OFFSET @skip
