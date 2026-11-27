SELECT '%' || lower(split_part(full_name, ' ', 1) || ' ' || split_part(full_name, ' ', 2)) || '%' AS pattern FROM shop.customers ORDER BY id OFFSET (SELECT count(*) / 2 FROM shop.customers) LIMIT 1
