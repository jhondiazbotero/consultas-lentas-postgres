CREATE INDEX ix_orders_customer_created_at ON shop.orders (customer_id, created_at);
