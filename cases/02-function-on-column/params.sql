SELECT upper(email) AS email FROM shop.customers ORDER BY id OFFSET (SELECT count(*) / 2 FROM shop.customers) LIMIT 1
