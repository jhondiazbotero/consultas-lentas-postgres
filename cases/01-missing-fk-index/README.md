# Caso 01: Llave foránea sin índice

## Qué pide la pantalla

Una pantalla con los últimos 10 pedidos de un cliente, del más reciente al más viejo. Para medir se usa el cliente con más pedidos, que es el caso más pesado de esta pantalla.

## La consulta lenta

`orders.customer_id` es una llave foránea. PostgreSQL crea índice para las llaves primarias y las restricciones `UNIQUE`, pero no para las llaves foráneas, así que esta columna no tiene ninguno.

```sql
SELECT id, status, created_at, total FROM shop.orders WHERE customer_id = @customer_id ORDER BY created_at DESC, id DESC LIMIT 10
```

## Por qué es lenta

Sin índice por `customer_id`, la única forma de encontrar los pedidos de un cliente es leer la tabla `orders` completa y quedarse con las filas que coinciden. Después ordena las que quedan. Plan de la consulta lenta, recortado:

```text
Limit  (cost=21593.08..21593.09 rows=6 width=31) (actual time=23.919..23.922 rows=10.00 loops=1)
  Buffers: shared hit=9093
  ->  Sort  (cost=21593.08..21593.09 rows=6 width=31) (actual time=23.917..23.919 rows=10.00 loops=1)
        ...
        ->  Seq Scan on orders  (cost=0.00..21593.00 rows=6 width=31) (actual time=0.948..23.892 rows=19.00 loops=1)
              Filter: (customer_id = '171696'::bigint)
              Rows Removed by Filter: 999981
```

Lee el millón de pedidos para quedarse con 19 y de ahí devolver 10. Cada pantalla que abre un cliente paga ese recorrido.

## El arreglo

Un índice sobre la llave foránea, con las dos columnas del orden:

```sql
CREATE INDEX ix_orders_customer_created ON shop.orders (customer_id, created_at DESC, id DESC);
```

La consulta rápida es idéntica a la lenta: lo único que cambia es el índice. Plan de la consulta rápida, recortado:

```text
Limit  (cost=28.16..28.18 rows=6 width=31) (actual time=0.021..0.022 rows=10.00 loops=1)
  Buffers: shared hit=22
  ->  Sort  (cost=28.16..28.18 rows=6 width=31) (actual time=0.020..0.021 rows=10.00 loops=1)
        ...
        ->  Bitmap Heap Scan on orders  (cost=4.47..28.08 rows=6 width=31) (actual time=0.009..0.017 rows=19.00 loops=1)
              Recheck Cond: (customer_id = '171696'::bigint)
              Heap Blocks: exact=19
              ...
              ->  Bitmap Index Scan on ix_orders_customer_created  (cost=0.00..4.47 rows=6 width=0) (actual time=0.005..0.005 rows=19.00 loops=1)
                    Index Cond: (customer_id = '171696'::bigint)
```

El índice incluye `created_at DESC, id DESC` para poder servir el orden. Aun así el planificador no lo recorre en orden: estima 6 filas para el cliente, usa un `Bitmap Heap Scan` sobre sus 19 pedidos (`Heap Blocks: exact=19`) y deja que el `Sort` elija los 10 que se muestran. Solo toca las páginas de ese cliente. El orden del índice rinde más con clientes que tienen muchísimos pedidos, y este caso no lo mide: en los datos del laboratorio ningún cliente pasa de 19 pedidos.

## Lo que cuesta

El tamaño del índice y el tiempo de crearlo están en la medición de abajo. Además cada pedido nuevo escribe una entrada más, y cambiar la fecha o el cliente de un pedido obliga a mover su entrada. Con tan pocos pedidos por cliente, incluso el mayor, un índice solo sobre `customer_id` habría bastado y pesaría menos. No se midió esa alternativa.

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
