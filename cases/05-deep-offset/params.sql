WITH p AS (SELECT (count(*) * 9 / 10)::int AS skip FROM shop.orders)
SELECT p.skip, o.created_at AS after_created_at, o.id AS after_id
FROM p, LATERAL (SELECT created_at, id FROM shop.orders ORDER BY created_at, id OFFSET p.skip - 1 LIMIT 1) AS o
