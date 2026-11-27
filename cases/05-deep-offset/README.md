# Caso 05: Paginación profunda con OFFSET

## Qué pide la pantalla

El listado de pedidos por fecha, y alguien salta a una página muy avanzada (cerca del 90 % del recorrido).

## La consulta lenta

El orden de la pantalla ya tiene un índice sobre `(created_at, id)`. Es lo que ya existía:

```sql
CREATE INDEX ix_orders_created_id ON shop.orders (created_at, id);
```

La consulta lenta:

```sql
SELECT id, customer_id, created_at, total FROM shop.orders ORDER BY created_at, id LIMIT 50 OFFSET @skip
```

## Por qué es lenta

`OFFSET` no salta filas: las lee y las descarta. Entre más profunda la página, más trabajo, aunque el índice exista. Esta consulta no tiene expectativa de plan: el planificador usa el índice y el plan parece sano. La delatan los bloques que lee. Plan de la consulta lenta, recortado:

```text
Limit  (cost=60087.97..60091.31 rows=50 width=30) (actual time=374.722..374.741 rows=50.00 loops=1)
  Buffers: shared hit=903412
  ->  Index Scan using ix_orders_created_id on orders  (cost=0.42..66764.37 rows=1000000 width=30) (actual time=0.009..356.820 rows=900050.00 loops=1)
```

Recorre el índice y la tabla 900050 filas para devolver 50, y el conteo de bloques lo muestra en la línea de `Buffers`.

## El arreglo

No hay DDL. La paginación pasa a ser por llave: la pantalla recuerda la última fila que mostró (su fecha y su id) y pide las que siguen:

```sql
SELECT id, customer_id, created_at, total FROM shop.orders WHERE (created_at, id) > (@after_created_at, @after_id) ORDER BY created_at, id LIMIT 50
```

La condición `(created_at, id) > (…)` entra al índice directamente en la posición de la página anterior. Plan de la consulta rápida, recortado:

```text
Limit  (cost=0.42..19.78 rows=50 width=30) (actual time=0.005..0.020 rows=50.00 loops=1)
  Buffers: shared hit=53
  ->  Index Scan using ix_orders_created_id on orders  (cost=0.42..39753.60 rows=102700 width=30) (actual time=0.005..0.018 rows=50.00 loops=1)
        Index Cond: (ROW(created_at, id) > ROW('2026-04-01 05:42:42+00'::timestamp with time zone, '842335'::bigint))
```

Lee las 50 filas que pide la pantalla y unas pocas páginas del índice para llegar a ellas.

## Lo que cuesta

Nada en disco ni en escrituras. El costo está en la pantalla: ya no puede saltar a la «página 900», solo a la siguiente (o a la anterior, con una consulta en el otro sentido), y tiene que guardar la última fila vista en lugar de un número de página.

## Cuándo no aplica

- Si el usuario tiene que saltar a una página por su número, la paginación por llave no lo permite.
- Si el orden no termina en una columna única, hay que agregarla (aquí es el `id`) o se pierden o se repiten filas.
- Si el listado es corto, el `OFFSET` no pesa.

## Medición

<!-- measured:start -->
| Medida | Lenta | Rápida |
|---|---|---|
| Mediana | 349.37 ms | 0.024 ms |
| Mínimo – máximo | 327.73 – 462.06 ms | 0.020 – 0.028 ms |
| Bloques leídos | 903,412 | 53 |
| Filas devueltas | 50 | 50 |

Mismo resultado: sí
<!-- measured:end -->
