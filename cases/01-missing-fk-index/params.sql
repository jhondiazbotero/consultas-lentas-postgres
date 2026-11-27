SELECT id AS customer_id FROM shop.customers ORDER BY id OFFSET (SELECT count(*) / 2 FROM shop.customers) LIMIT 1
