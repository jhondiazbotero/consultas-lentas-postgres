SELECT id, status, created_at, total FROM shop.orders WHERE customer_id = @customer_id ORDER BY created_at DESC, id DESC LIMIT 10
