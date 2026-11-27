# Caso 01: Llave foránea sin índice

## Qué pide la pantalla

Una pantalla con los últimos 20 pedidos de un cliente, del más reciente al más viejo.

## La consulta lenta

`orders.customer_id` es una llave foránea. PostgreSQL crea índice para las llaves primarias y las restricciones `UNIQUE`, pero no para las llaves foráneas, así que esta columna no tiene ninguno.

```sql
SELECT id, status, created_at, total FROM shop.orders WHERE customer_id = @customer_id ORDER BY created_at DESC, id DESC LIMIT 20
```

## Por qué es lenta

Sin índice por `customer_id`, la única forma de encontrar los pedidos de un cliente es leer la tabla `orders` completa y quedarse con las filas que coinciden. Después ordena esas pocas. Plan de la consulta lenta, recortado:

```text
Limit  (cost=21593.08..21593.09 rows=6 width=31) (actual time=23.925..23.927 rows=4.00 loops=1)
  Buffers: shared hit=9093
  ->  Sort  (cost=21593.08..21593.09 rows=6 width=31) (actual time=23.923..23.925 rows=4.00 loops=1)
        ...
        ->  Seq Scan on orders  (cost=0.00..21593.00 rows=6 width=31) (actual time=0.419..23.911 rows=4.00 loops=1)
              Filter: (customer_id = '100001'::bigint)
              Rows Removed by Filter: 999996
```

Lee el millón de pedidos para devolver cuatro. Cada pantalla que abre un cliente paga ese recorrido.

## El arreglo

Un índice sobre la llave foránea, con las dos columnas del orden:

```sql
CREATE INDEX ix_orders_customer_created ON shop.orders (customer_id, created_at DESC, id DESC);
```

La consulta rápida es idéntica a la lenta: lo único que cambia es el índice. Plan de la consulta rápida, recortado:

```text
Limit  (cost=28.16..28.18 rows=6 width=31) (actual time=0.006..0.007 rows=4.00 loops=1)
  Buffers: shared hit=7
  ->  Sort  (cost=28.16..28.18 rows=6 width=31) (actual time=0.006..0.006 rows=4.00 loops=1)
        ...
        ->  Bitmap Heap Scan on orders  (cost=4.47..28.08 rows=6 width=31) (actual time=0.004..0.005 rows=4.00 loops=1)
              Recheck Cond: (customer_id = '100001'::bigint)
              ...
              ->  Bitmap Index Scan on ix_orders_customer_created  (cost=0.00..4.47 rows=6 width=0) (actual time=0.002..0.002 rows=4.00 loops=1)
                    Index Cond: (customer_id = '100001'::bigint)
```

El índice incluye `created_at DESC, id DESC` para poder servir el orden. Este cliente tiene pocos pedidos, y con tan pocos el planificador prefiere un `Bitmap Heap Scan` y ordena aparte en lugar de recorrer el índice ya ordenado. Aun así solo toca las páginas de ese cliente. El orden del índice rinde más con clientes que tienen muchísimos pedidos, y este caso no lo mide.

## Lo que cuesta

El tamaño del índice y el tiempo de crearlo están en la medición de abajo. Además cada pedido nuevo escribe una entrada más, y cambiar la fecha o el cliente de un pedido obliga a mover su entrada. Con tan pocos pedidos por cliente, un índice solo sobre `customer_id` habría bastado y pesaría menos. No se midió esa alternativa.

## Cuándo no aplica

- Si la tabla es pequeña, leerla completa es barato y el índice no se nota.
- Si casi nunca se busca por esa columna, el índice solo agrega costo de escritura.
- Si la tabla recibe escrituras todo el tiempo y casi no se consulta por cliente, conviene pesarlo antes.

## Medición

<!-- measured:start -->
| Medida | Lenta | Rápida |
|---|---|---|
| Mediana | 23.26 ms | 0.024 ms |
| Mínimo – máximo | 22.37 – 24.32 ms | 0.015 – 0.032 ms |
| Bloques leídos | 9,093 | 22 |
| Filas devueltas | 10 | 10 |

Arreglo: 351.62 ms, índice `ix_orders_customer_created` de 38.7 MB.

Mismo resultado: sí
<!-- measured:end -->
