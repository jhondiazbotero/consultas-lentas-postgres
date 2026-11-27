# Caso 07: Índice que trae todo lo que pide la consulta

## Qué pide la pantalla

Las líneas de pedido de un producto, con cantidad y precio, ordenadas por pedido.

## La consulta lenta

Ya existe un índice por `product_id`. Es lo que ya existía:

```sql
CREATE INDEX ix_order_items_product ON shop.order_items (product_id);
```

La consulta lenta:

```sql
SELECT order_id, quantity, unit_price FROM shop.order_items WHERE product_id = @product_id ORDER BY order_id
```

## Por qué es lenta

El índice se usa, pero guarda solo `product_id`. Para cada entrada hay que ir a la tabla a buscar `quantity` y `unit_price`, y después ordenar por pedido. Plan de la consulta lenta, recortado:

```text
Sort  (cost=581.74..582.12 rows=151 width=18) (actual time=0.078..0.081 rows=139.00 loops=1)
  ...
  Buffers: shared hit=142
  ->  Bitmap Heap Scan on order_items  (cost=5.60..576.27 rows=151 width=18) (actual time=0.018..0.070 rows=139.00 loops=1)
        Recheck Cond: (product_id = '10001'::bigint)
        Heap Blocks: exact=139
        ...
        ->  Bitmap Index Scan on ix_order_items_product  (cost=0.00..5.56 rows=151 width=0) (actual time=0.007..0.007 rows=139.00 loops=1)
```

Casi una página de la tabla por cada fila (`Heap Blocks: exact=139` para 139 filas).

## El arreglo

Un índice con las columnas de la búsqueda y del orden, más las dos que se leen (`INCLUDE`):

```sql
CREATE INDEX ix_order_items_product_covering ON shop.order_items (product_id, order_id) INCLUDE (quantity, unit_price);
```

La consulta rápida es idéntica a la lenta. Plan de la consulta rápida, recortado:

```text
Index Only Scan using ix_order_items_product_covering on order_items  (cost=0.43..7.04 rows=149 width=18) (actual time=0.006..0.015 rows=139.00 loops=1)
  Index Cond: (product_id = '10001'::bigint)
  Heap Fetches: 0
  Index Searches: 1
  Buffers: shared hit=5
```

La consulta se responde solo con el índice (`Index Only Scan`) y las filas ya salen en orden, así que no hay `Sort`. `Heap Fetches: 0` dice que no hubo que mirar la tabla. Eso depende del mapa de visibilidad: por eso el sembrado termina con `VACUUM ANALYZE`, y en una tabla con muchas escrituras recientes rinde menos.

## Lo que cuesta

Aquí el costo es alto para lo que se gana. El índice que cubre repite `quantity` y `unit_price` de todas las líneas de pedido, y es el más grande y el más lento de crear de los índices que crea el laboratorio (ver la medición de abajo). La consulta ya tardaba centésimas de milisegundo; la mejora es real en bloques leídos, pero pequeña en tiempo. Solo vale la pena si esta consulta se repite muchísimo o si la tabla es mucho más grande. El caso está para mostrar la técnica y su precio, no para recomendarla sin medir.

## Cuándo no aplica

- Si la consulta ya es rápida y no se repite mucho, el índice pesa más de lo que ayuda.
- Si la tabla recibe muchas escrituras, el mapa de visibilidad se desactualiza y el `Index Only Scan` vuelve a leer la tabla.
- Si la consulta pide más columnas, hay que sumarlas al índice o se pierde el efecto.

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
