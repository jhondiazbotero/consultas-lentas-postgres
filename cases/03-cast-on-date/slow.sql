SELECT id, customer_id, total FROM shop.orders WHERE created_at::date = @day ORDER BY id
