-- Idempotent: running it again rebuilds the schema from scratch.
DROP SCHEMA IF EXISTS shop CASCADE;
CREATE SCHEMA shop;

-- On purpose there are no indexes besides the PK and UNIQUE ones: each case creates its own.

CREATE TABLE shop.customers (
    id           bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    email        text        NOT NULL UNIQUE,
    full_name    text        NOT NULL,
    country_code text        NOT NULL CHECK (country_code ~ '^[A-Z]{2}$'),
    created_at   timestamptz NOT NULL
);

CREATE TABLE shop.products (
    id         bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    sku        text          NOT NULL UNIQUE,
    name       text          NOT NULL,
    category   text          NOT NULL,
    price      numeric(12,2) NOT NULL CHECK (price > 0),
    created_at timestamptz   NOT NULL
);

CREATE TABLE shop.orders (
    id          bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    customer_id bigint        NOT NULL REFERENCES shop.customers,
    status      text          NOT NULL CHECK (status IN ('pending', 'paid', 'shipped', 'delivered', 'cancelled')),
    created_at  timestamptz   NOT NULL,
    total       numeric(12,2) NOT NULL
);

CREATE TABLE shop.order_items (
    id         bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    order_id   bigint        NOT NULL REFERENCES shop.orders,
    product_id bigint        NOT NULL REFERENCES shop.products,
    quantity   int           NOT NULL CHECK (quantity > 0),
    unit_price numeric(12,2) NOT NULL
);
