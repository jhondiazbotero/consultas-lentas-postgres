# Caso 01: llave foránea sin índice

Problema: `orders.customer_id` es una llave foránea, pero PostgreSQL no crea índice para ella; pedir los últimos pedidos de un cliente recorre toda la tabla `orders` y la ordena.
Arreglo: un índice `(customer_id, created_at DESC, id DESC)` deja los pedidos de cada cliente ya ordenados, así que se leen solo los 20 que se piden.
La consulta es la misma antes y después; solo cambia el índice.
Las cifras medidas se agregan al final del proyecto (documento provisional).
