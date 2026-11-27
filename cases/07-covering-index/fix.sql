CREATE INDEX ix_order_items_product_covering ON shop.order_items (product_id, order_id) INCLUDE (quantity, unit_price);
