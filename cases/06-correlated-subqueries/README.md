# Caso 06: Subconsultas que se repiten por cada fila

## Qué pide la pantalla

Un reporte con los clientes de un país, el número de pedidos de cada uno y la fecha de su último pedido. Para medir se usa el país con más clientes.

## La consulta lenta

Ya existe un índice sobre `(customer_id, created_at)`. Es lo que ya existía:

```sql
CREATE INDEX ix_orders_customer_created_at ON shop.orders (customer_id, created_at);
```

La consulta lenta:

```sql
SELECT c.id, c.full_name,
       (SELECT count(*) FROM shop.orders o WHERE o.customer_id = c.id) AS order_count,
       (SELECT max(o.created_at) FROM shop.orders o WHERE o.customer_id = c.id) AS last_order_at
FROM shop.customers c
WHERE c.country_code = @country
ORDER BY c.id
```

## Por qué es lenta

Cada subconsulta se ejecuta una vez por cada cliente, o sea dos veces por fila. Es el «N+1» de las aplicaciones, pero dentro de SQL. Cada búsqueda es rápida, y aun así son decenas de miles de búsquedas. Plan de la consulta lenta, recortado:

```text
Index Scan using customers_pkey on customers c  (cost=0.42..465283.80 rows=80540 width=46) (actual time=0.039..186.344 rows=79876.00 loops=1)
  Filter: (country_code = 'CO'::text)
  Rows Removed by Filter: 120124
  ...
  Buffers: shared hit=483707
  SubPlan 1
    ->  Aggregate  (cost=4.54..4.55 rows=1 width=8) (actual time=0.001..0.001 rows=1.00 loops=79876)
          ...
          ->  Index Only Scan using ix_orders_customer_created_at on orders o  (cost=0.42..4.53 rows=6 width=0) (actual time=0.001..0.001 rows=5.00 loops=79876)
  ...
  SubPlan 3
                  ...
                  ->  Index Only Scan Backward using ix_orders_customer_created_at on orders o_1  (cost=0.42..4.53 rows=6 width=8) (actual time=0.001..0.001 rows=0.99 loops=79876)
```

Los nodos con `loops=79876` son las subconsultas: `SubPlan 1` cuenta los pedidos y `SubPlan 3` busca el último con un `Index Only Scan Backward`. Son dos búsquedas en el índice por cada cliente del país.

## El arreglo

Un solo `JOIN` con `GROUP BY`, que calcula las dos columnas juntas:

```sql
SELECT c.id, c.full_name, count(o.customer_id) AS order_count, max(o.created_at) AS last_order_at
FROM shop.customers c
LEFT JOIN shop.orders o ON o.customer_id = c.id
WHERE c.country_code = @country
GROUP BY c.id, c.full_name
ORDER BY c.id
```

Fíjate en `count(o.customer_id)`: cuenta una columna que está en el índice. Con `count(o.id)` la consulta tendría que ir a la tabla por cada pedido, porque `id` no está en el índice. El cliente sin pedidos sale con 0 y fecha nula, en las dos versiones.

Plan de la consulta rápida, recortado:

```text
GroupAggregate  (cost=4.50..49247.99 rows=80540 width=46) (actual time=0.016..140.955 rows=79876.00 loops=1)
  ...
  Buffers: shared hit=7106
  ->  Merge Left Join  (cost=4.50..45422.34 rows=402700 width=46) (actual time=0.011..114.610 rows=399582.00 loops=1)
        Merge Cond: (c.id = o.customer_id)
        ...
        ->  Index Only Scan using ix_orders_customer_created_at on orders o  (cost=0.42..30408.42 rows=1000000 width=16) (actual time=0.005..52.247 rows=999990.00 loops=1)
              Heap Fetches: 0
```

Sigue siendo un `Merge Left Join`, pero ahora recorre el índice de pedidos una sola vez, entero, y sin tocar la tabla (`Heap Fetches: 0`).

### El tropiezo del caso

La primera versión de este caso salió peor que el original. Usaba `count(o.id)` y un índice solo sobre `customer_id`. Medida a escala completa, la rápida tardó 574.65 ms y la lenta 447.01 ms. El planificador eligió un `Merge Join` que recorría el millón de pedidos por el índice y, para leer el `id` y la fecha, iba a la tabla pedido por pedido. Sin ningún índice, el mismo `JOIN` hacía un `Hash Join` y tardaba 219 ms: mejor que con el índice a medias. Se rediseñó con el índice `(customer_id, created_at)` y `count(o.customer_id)`, y entonces todo se resuelve con el índice. Esas cifras son de esa primera corrida, que no está en el repo; las de la medición de abajo son de la versión final.

## Lo que cuesta

Nada nuevo en disco, porque usa el índice que ya existía, pero ese índice tiene que incluir `created_at` además de `customer_id`, para que no haya que ir a la tabla. El `JOIN` también es una consulta más difícil de leer que dos subconsultas sueltas.

## Cuándo no aplica

- Si la pantalla muestra pocos clientes a la vez (por ejemplo, 20 por página), las subconsultas corren solo para esos y el problema casi no se nota.
- Si se necesitan columnas del último pedido (no solo su fecha), el `GROUP BY` ya no alcanza y hay que usar otra forma, como `LATERAL`.
- Si no hay índice por `customer_id`, el plan cambia y hay que medirlo de nuevo.

## Medición

<!-- measured:start -->
| Medida | Lenta | Rápida |
|---|---|---|
| Mediana | 155.99 ms | 88.89 ms |
| Mínimo – máximo | 149.97 – 172.11 ms | 87.33 – 90.86 ms |
| Bloques leídos | 483,707 | 7,106 |
| Filas devueltas | 79,876 | 79,876 |

Mismo resultado: sí
<!-- measured:end -->
