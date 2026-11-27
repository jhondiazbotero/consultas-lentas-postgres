SELECT customer_id FROM shop.orders GROUP BY customer_id ORDER BY count(*) DESC, customer_id LIMIT 1
