SELECT order_id, quantity, unit_price FROM shop.order_items WHERE product_id = @product_id ORDER BY order_id
