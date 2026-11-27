# Caso 08: Índice parcial para la cola de pendientes

## Qué pide la pantalla

La cola de trabajo con los 100 pedidos pendientes más antiguos.

## La consulta lenta

La consulta lenta:

```sql
SELECT id, customer_id, created_at FROM shop.orders WHERE status = 'pending' ORDER BY created_at, id LIMIT 100
```

## Por qué es lenta

Los pendientes son una parte pequeña de la tabla (alrededor del 2 %). Sin índice, PostgreSQL lee todos los pedidos para encontrarlos y después ordena los que halló. Plan de la consulta lenta, recortado:

```text
Limit  (cost=22389.22..22389.47 rows=100 width=24) (actual time=28.586..28.595 rows=100.00 loops=1)
  Buffers: shared hit=9093
  ->  Sort  (cost=22389.22..22441.30 rows=20833 width=24) (actual time=28.585..28.589 rows=100.00 loops=1)
        ...
        Sort Method: top-N heapsort  Memory: 36kB
        ...
        ->  Seq Scan on orders  (cost=0.00..21593.00 rows=20833 width=24) (actual time=0.006..27.398 rows=20070.00 loops=1)
              Filter: (status = 'pending'::text)
              Rows Removed by Filter: 979930
```

Descarta 979930 filas para quedarse con 20070, y de ahí saca 100.

## El arreglo

Un índice parcial: solo guarda los pedidos pendientes, ordenados por fecha:

```sql
CREATE INDEX ix_orders_pending_created ON shop.orders (created_at, id) WHERE status = 'pending';
```

La consulta rápida es idéntica a la lenta. Plan de la consulta rápida, recortado:

```text
Limit  (cost=0.29..175.11 rows=100 width=24) (actual time=0.005..0.038 rows=100.00 loops=1)
  Buffers: shared hit=102
  ->  Index Scan using ix_orders_pending_created on orders  (cost=0.29..37004.64 rows=21167 width=24) (actual time=0.005..0.034 rows=100.00 loops=1)
```

El índice entrega las filas ya en orden, y el `LIMIT 100` corta después de leer 100. La consulta tiene que repetir la condición `status = 'pending'` para que el planificador pueda usar el índice.

## Lo que cuesta

Es el arreglo más barato de los que crean un índice, porque solo indexa los pedidos pendientes (tamaño y tiempo de creación, en la medición de abajo). Cada pedido que entra como pendiente agrega una entrada, y cada uno que cambia de estado sale del índice.

## Cuándo no aplica

- Si la consulta pregunta por otro estado, este índice no sirve: cubre solo `pending`.
- Si los pendientes fueran la mayoría de la tabla, el índice parcial no se distinguiría de uno completo.
- Si el estado llega como parámetro y el plan se prepara una sola vez, el planificador puede no poder probar que coincide con el índice.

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
