SELECT id, email, full_name FROM shop.customers WHERE lower(email) = lower(@email) ORDER BY id
