SELECT id, customer_id, created_at FROM shop.orders WHERE status = 'pending' ORDER BY created_at, id LIMIT 100
