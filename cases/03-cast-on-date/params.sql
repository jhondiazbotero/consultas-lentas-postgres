SELECT a.day
FROM (SELECT DISTINCT created_at::date AS day FROM shop.orders WHERE created_at = date_trunc('day', created_at)) AS a
JOIN (SELECT DISTINCT created_at::date AS day FROM shop.orders WHERE created_at = date_trunc('day', created_at)) AS b ON b.day = a.day + 1
ORDER BY a.day
LIMIT 1
