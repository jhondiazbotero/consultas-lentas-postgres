# Caso 03: Fecha convertida en la condición

## Qué pide la pantalla

Un reporte con los pedidos de un día concreto.

## La consulta lenta

Antes de empezar existe un índice sobre `created_at`. Es lo que ya existía:

```sql
CREATE INDEX ix_orders_created_at ON shop.orders (created_at);
```

La consulta lenta:

```sql
SELECT id, customer_id, total FROM shop.orders WHERE created_at::date = @day ORDER BY id
```

## Por qué es lenta

El índice está, pero la condición `created_at::date = @day` convierte la columna en cada fila antes de comparar. El índice guarda fechas con hora, no fechas, así que no se puede usar para esa comparación. Plan de la consulta lenta, recortado:

```text
Sort  (cost=24400.19..24412.69 rows=5000 width=22) (actual time=60.878..60.904 rows=1083.00 loops=1)
  ...
  Buffers: shared hit=9093
  ->  Seq Scan on orders  (cost=0.00..24093.00 rows=5000 width=22) (actual time=0.064..60.752 rows=1083.00 loops=1)
        Filter: ((created_at)::date = '2025-03-14'::date)
        Rows Removed by Filter: 998917
```

Recorre toda la tabla aunque el índice exista.

## El arreglo

No hay DDL. La consulta se escribe como un rango, desde el inicio del día hasta antes del inicio del siguiente:

```sql
SELECT id, customer_id, total FROM shop.orders WHERE created_at >= @day::timestamptz AND created_at < (@day + 1)::timestamptz ORDER BY id
```

La equivalencia vale porque la sesión fija `TimeZone = 'UTC'`: el rango toma la fecha a medianoche de esa zona, y `::date` la corta en esa misma zona. En otra zona horaria, el «día» de una consulta y el de la otra no coincidirían.

Plan de la consulta rápida, recortado:

```text
Sort  (cost=3120.95..3123.61 rows=1066 width=22) (actual time=0.440..0.464 rows=1083.00 loops=1)
  ...
  Buffers: shared hit=1025
  ->  Bitmap Heap Scan on orders  (cost=23.36..3067.34 rows=1066 width=22) (actual time=0.117..0.375 rows=1083.00 loops=1)
        ...
        ->  Bitmap Index Scan on ix_orders_created_at  (cost=0.00..23.09 rows=1066 width=0) (actual time=0.052..0.052 rows=1083.00 loops=1)
```

Usa el índice, pero casi lee una página de la tabla por cada fila (el plan completo muestra `Heap Blocks: exact=1019` para 1083 filas): los pedidos de un día están repartidos por toda la tabla. Por eso lee más bloques de los que se esperaría de una búsqueda por índice.

## Lo que cuesta

Nada en disco: usa el índice que ya existía. El costo está en la consulta: es más larga, y quien la edite tiene que acordarse de no volver a convertir la columna.

## Cuándo no aplica

- Si el «día» del negocio no es el de UTC, hay que calcular los límites del rango en la zona del negocio.
- Si el reporte devuelve una parte grande de la tabla, el planificador puede preferir leerla completa.
- Si no existe el índice sobre `created_at`, reescribir la condición no alcanza.

## Medición

<!-- measured:start -->
| Medida | Lenta | Rápida |
|---|---|---|
| Mediana | 61.81 ms | 0.429 ms |
| Mínimo – máximo | 60.54 – 63.77 ms | 0.369 – 0.580 ms |
| Bloques leídos | 9,093 | 1,011 |
| Filas devueltas | 1,069 | 1,069 |

Mismo resultado: sí
<!-- measured:end -->
