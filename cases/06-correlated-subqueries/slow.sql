SELECT c.id, c.full_name,
       (SELECT count(*) FROM shop.orders o WHERE o.customer_id = c.id) AS order_count,
       (SELECT max(o.created_at) FROM shop.orders o WHERE o.customer_id = c.id) AS last_order_at
FROM shop.customers c
WHERE c.country_code = @country
ORDER BY c.id
