SELECT id AS product_id FROM shop.products ORDER BY id OFFSET (SELECT count(*) / 2 FROM shop.products) LIMIT 1
