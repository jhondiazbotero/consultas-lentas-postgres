# Caso 01: llave foránea sin índice

Problema: `orders.customer_id` es una llave foránea, pero PostgreSQL no crea índice para ella; pedir los últimos pedidos de un cliente recorre toda la tabla `orders` y la ordena.
Arreglo: un índice `(customer_id, created_at DESC, id DESC)` deja los pedidos de cada cliente ya ordenados, así que se leen solo los 20 que se piden.
La consulta es la misma antes y después; solo cambia el índice.
Las cifras medidas se agregan al final del proyecto (documento provisional).

## Medición

<!-- measured:start -->
| Medida | Lenta | Rápida |
|---|---|---|
| Mediana | 23.45 ms | 0.015 ms |
| Mínimo – máximo | 22.64 – 25.50 ms | 0.010 – 0.092 ms |
| Bloques leídos | 9,093 | 7 |
| Filas devueltas | 4 | 4 |

Arreglo: 339.26 ms, índice `ix_orders_customer_created` de 38.7 MB.

Mismo resultado: sí
<!-- measured:end -->
