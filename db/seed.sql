-- Deterministic data generator for the shop schema. Usage:
--   SELECT shop.seed(10000, 2000, 50000);   -- "ci" scale
--   VACUUM ANALYZE;                         -- run by the caller: it cannot run inside a function
-- Everything is set-based and the setseed call makes two runs produce identical rows.
CREATE OR REPLACE FUNCTION shop.seed(p_customers int, p_products int, p_orders int)
RETURNS void
LANGUAGE plpgsql
AS $$
DECLARE
    first_names text[] := ARRAY[
        'José', 'María', 'Juan', 'Ana', 'Carlos', 'Lucía', 'Andrés', 'Camila', 'Luis', 'Valentina',
        'Sofía', 'Miguel', 'Daniela', 'Jorge', 'Paula', 'Felipe', 'Natalia', 'Diego', 'Laura', 'Santiago',
        'Carolina', 'Sebastián', 'Gabriela', 'Mateo', 'Isabella', 'Nicolás', 'Juliana', 'Tomás', 'Mariana', 'Emilio'];
    last_names text[] := ARRAY[
        'García', 'Rodríguez', 'Martínez', 'López', 'González', 'Pérez', 'Sánchez', 'Ramírez', 'Torres', 'Flores',
        'Rivera', 'Gómez', 'Díaz', 'Reyes', 'Morales', 'Cruz', 'Ortiz', 'Gutiérrez', 'Chávez', 'Ramos',
        'Vargas', 'Castillo', 'Jiménez', 'Moreno', 'Romero', 'Herrera', 'Medina', 'Aguilar', 'Vega', 'Castro'];
    adjectives text[] := ARRAY['Classic', 'Compact', 'Deluxe', 'Eco', 'Flexible', 'Portable', 'Premium', 'Rugged', 'Smart', 'Sturdy'];
    nouns text[] := ARRAY['Lamp', 'Chair', 'Bottle', 'Backpack', 'Notebook', 'Speaker', 'Kettle', 'Mat', 'Cable', 'Shelf'];
    categories text[] := ARRAY['Electronics', 'Books', 'Home', 'Garden', 'Toys', 'Sports', 'Beauty', 'Grocery', 'Office', 'Clothing'];
BEGIN
    PERFORM set_config('max_parallel_workers_per_gather', '0', true);
    PERFORM set_config('TimeZone', 'UTC', true);
    PERFORM setseed(0.42);

    TRUNCATE shop.order_items, shop.orders, shop.products, shop.customers RESTART IDENTITY;

    INSERT INTO shop.customers (id, email, full_name, country_code, created_at)
    OVERRIDING SYSTEM VALUE
    SELECT c.id,
           translate(first_names[c.n1], 'áéíóúÁÉÍÓÚñÑüÜ', 'aeiouAEIOUnNuU') || '.'
               || translate(last_names[c.n2], 'áéíóúÁÉÍÓÚñÑüÜ', 'aeiouAEIOUnNuU') || c.id || '@Example.com',
           first_names[c.n1] || ' ' || last_names[c.n2] || ' ' || last_names[c.n3],
           CASE WHEN c.r < 0.40 THEN 'CO'
                WHEN c.r < 0.60 THEN 'MX'
                WHEN c.r < 0.70 THEN 'US'
                WHEN c.r < 0.78 THEN 'ES'
                WHEN c.r < 0.85 THEN 'AR'
                WHEN c.r < 0.91 THEN 'CL'
                WHEN c.r < 0.96 THEN 'PE'
                ELSE 'EC' END,
           timestamptz '2023-01-01 00:00:00+00' + c.secs * interval '1 second'
    FROM (SELECT g AS id,
                 1 + floor(random() * 30)::int AS n1,
                 1 + floor(random() * 30)::int AS n2,
                 1 + floor(random() * 30)::int AS n3,
                 random() AS r,
                 floor(random() * 110332800)::bigint AS secs   -- 2023-01-01 .. 2026-06-30 23:59:59
          FROM generate_series(1, p_customers) AS g) AS c
    ORDER BY c.id;

    INSERT INTO shop.products (id, sku, name, category, price, created_at)
    OVERRIDING SYSTEM VALUE
    SELECT p.id,
           'SKU-' || lpad(p.id::text, 6, '0'),
           adjectives[p.a] || ' ' || nouns[p.n] || ' ' || p.id,
           categories[p.c],
           p.price,
           timestamptz '2023-01-01 00:00:00+00' + p.secs * interval '1 second'
    FROM (SELECT g AS id,
                 1 + floor(random() * 10)::int AS a,
                 1 + floor(random() * 10)::int AS n,
                 1 + floor(random() * 10)::int AS c,
                 round((1 + random() * 499)::numeric, 2) AS price,
                 floor(random() * 31536000)::bigint AS secs   -- 2023-01-01 .. 2024-01-01
          FROM generate_series(1, p_products) AS g) AS p
    ORDER BY p.id;

    -- Lines first, in a temporary table, so orders get their total without a mass UPDATE.
    DROP TABLE IF EXISTS pg_temp.seed_lines;
    CREATE TEMP TABLE seed_lines ON COMMIT DROP AS
    SELECT r.order_id, r.line_no, r.product_id, r.quantity, pr.price AS unit_price
    FROM (SELECT o.id AS order_id,
                 l AS line_no,
                 1 + floor(random() * p_products)::bigint AS product_id,
                 1 + floor(random() * 4)::int AS quantity
          FROM (SELECT g AS id, 1 + floor(random() * 5)::int AS line_count
                FROM generate_series(1, p_orders) AS g) AS o
          CROSS JOIN LATERAL generate_series(1, o.line_count) AS l) AS r
    JOIN shop.products pr ON pr.id = r.product_id;

    INSERT INTO shop.orders (id, customer_id, status, created_at, total)
    OVERRIDING SYSTEM VALUE
    SELECT o.id,
           o.customer_id,
           CASE WHEN o.r < 0.02 THEN 'pending'
                WHEN o.r < 0.07 THEN 'cancelled'
                WHEN o.r < 0.17 THEN 'paid'
                WHEN o.r < 0.30 THEN 'shipped'
                ELSE 'delivered' END,
           -- Orders loaded with a date and no time land at 00:00:00, which is what makes the date boundary of case 03 testable.
           CASE WHEN o.id % 100 = 0
                THEN date_trunc('day', timestamptz '2024-01-01 00:00:00+00' + o.secs * interval '1 second')
                ELSE timestamptz '2024-01-01 00:00:00+00' + o.secs * interval '1 second' END,
           t.total
    FROM (SELECT g AS id,
                 1 + floor(random() * p_customers)::bigint AS customer_id,
                 random() AS r,
                 floor(random() * 78796800)::bigint AS secs   -- 2024-01-01 .. 2026-06-30 23:59:59
          FROM generate_series(1, p_orders) AS g) AS o
    JOIN (SELECT order_id, sum(quantity * unit_price) AS total
          FROM seed_lines
          GROUP BY order_id) AS t ON t.order_id = o.id
    ORDER BY o.id;

    INSERT INTO shop.order_items (id, order_id, product_id, quantity, unit_price)
    OVERRIDING SYSTEM VALUE
    SELECT row_number() OVER (ORDER BY order_id, line_no), order_id, product_id, quantity, unit_price
    FROM seed_lines
    ORDER BY order_id, line_no;

    PERFORM setval(pg_get_serial_sequence('shop.customers', 'id'), coalesce(max(id), 0) + 1, false) FROM shop.customers;
    PERFORM setval(pg_get_serial_sequence('shop.products', 'id'), coalesce(max(id), 0) + 1, false) FROM shop.products;
    PERFORM setval(pg_get_serial_sequence('shop.orders', 'id'), coalesce(max(id), 0) + 1, false) FROM shop.orders;
    PERFORM setval(pg_get_serial_sequence('shop.order_items', 'id'), coalesce(max(id), 0) + 1, false) FROM shop.order_items;
END;
$$;
