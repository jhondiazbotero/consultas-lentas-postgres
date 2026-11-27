SELECT country_code AS country FROM shop.customers GROUP BY country_code ORDER BY count(*) DESC, country_code LIMIT 1
