CREATE INDEX ix_orders_pending_created ON shop.orders (created_at, id) WHERE status = 'pending';
