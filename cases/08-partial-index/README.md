# Caso 08: índice parcial para la cola de pendientes

Pantalla: la cola de trabajo con los 100 pedidos pendientes más antiguos.
Problema: los pendientes son una pequeña parte de la tabla; sin índice, la consulta recorre todos los pedidos para encontrarlos y después los ordena.
Arreglo: un índice parcial `(created_at, id) WHERE status = 'pending'`. Solo guarda el 2 % de los pedidos, así que pesa poco y entrega las filas ya en orden.
La consulta tiene que repetir la condición `status = 'pending'` para que el planificador pueda usar el índice.
Las cifras medidas se agregan al final del proyecto (documento provisional).

## Medición

<!-- measured:start -->
| Medida | Lenta | Rápida |
|---|---|---|
| Mediana | 28.41 ms | 0.037 ms |
| Mínimo – máximo | 28.09 – 29.72 ms | 0.024 – 0.045 ms |
| Bloques leídos | 9,093 | 102 |
| Filas devueltas | 100 | 100 |

Arreglo: 43.08 ms, índice `ix_orders_pending_created` de 632.0 kB.

Mismo resultado: sí
<!-- measured:end -->
