SELECT c.id, c.full_name, count(o.customer_id) AS order_count, max(o.created_at) AS last_order_at
FROM shop.customers c
LEFT JOIN shop.orders o ON o.customer_id = c.id
WHERE c.country_code = @country
GROUP BY c.id, c.full_name
ORDER BY c.id
