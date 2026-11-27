CREATE INDEX ix_orders_customer_created ON shop.orders (customer_id, created_at DESC, id DESC);
