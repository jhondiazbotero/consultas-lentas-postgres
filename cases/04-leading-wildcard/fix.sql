CREATE EXTENSION IF NOT EXISTS pg_trgm;
CREATE INDEX ix_customers_full_name_trgm ON shop.customers USING gin (full_name gin_trgm_ops);
