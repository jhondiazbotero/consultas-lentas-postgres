# Caso 06: subconsultas que se repiten por cada fila

Reporte: la lista de clientes de un país con cuántos pedidos tiene cada uno y la fecha de su último pedido.
Problema: cada subconsulta correlacionada se ejecuta una vez por cliente, dos veces por fila; es el «N+1» de las aplicaciones, pero dentro de SQL. El índice `(customer_id, created_at)` ya existe y aun así son decenas de miles de búsquedas pequeñas.
Arreglo: un solo `LEFT JOIN` con `GROUP BY`, que recorre el índice una vez y calcula las dos columnas juntas.
Detalle que importa: se cuenta `count(o.customer_id)` y no `count(o.id)`. Con `o.id` la consulta necesita leer la tabla y no le basta el índice. El cliente sin pedidos sale con 0 y fecha nula en las dos versiones.
Las cifras medidas se agregan al final del proyecto (documento provisional).

## Medición

<!-- measured:start -->
| Medida | Lenta | Rápida |
|---|---|---|
| Mediana | 157.48 ms | 89.53 ms |
| Mínimo – máximo | 153.11 – 165.75 ms | 86.69 – 90.44 ms |
| Bloques leídos | 483,707 | 7,106 |
| Filas devueltas | 79,876 | 79,876 |

Mismo resultado: sí
<!-- measured:end -->
