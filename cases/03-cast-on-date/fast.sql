SELECT id, customer_id, total FROM shop.orders WHERE created_at >= @day::timestamptz AND created_at < (@day + 1)::timestamptz ORDER BY id
