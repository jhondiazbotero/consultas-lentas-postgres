# Caso 07: índice que trae todo lo que pide la consulta

Pantalla: las líneas de pedido de un producto, con cantidad y precio, ordenadas por pedido.
Problema: el índice por `product_id` ya existe y se usa, pero para cada entrada hay que ir a la tabla a buscar `quantity` y `unit_price`, y después ordenar.
Arreglo: un índice `(product_id, order_id) INCLUDE (quantity, unit_price)`; la consulta se responde solo con el índice (index-only scan) y ya sale en orden.
El index-only scan depende del mapa de visibilidad, por eso el sembrado termina con `VACUUM ANALYZE`; en una tabla con muchas escrituras recientes rinde menos.
Las cifras medidas se agregan al final del proyecto (documento provisional).

## Medición

<!-- measured:start -->
| Medida | Lenta | Rápida |
|---|---|---|
| Mediana | 0.081 ms | 0.015 ms |
| Mínimo – máximo | 0.069 – 0.160 ms | 0.012 – 0.033 ms |
| Bloques leídos | 142 | 5 |
| Filas devueltas | 139 | 139 |

Arreglo: 1,462.49 ms, índice `ix_order_items_product_covering` de 141.8 MB.

Mismo resultado: sí
<!-- measured:end -->
