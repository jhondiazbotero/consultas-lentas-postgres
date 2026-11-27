# Caso 03: Fecha convertida en la condición

## Qué pide la pantalla

Un reporte con los pedidos de un día concreto.

En los sistemas reales hay pedidos que se cargan solo con fecha, sin hora: una importación, una hoja de cálculo, un formulario que no pide la hora. Entran a las 00:00:00. En los datos del laboratorio son el 1 % de los pedidos. El parámetro es el primer día que tiene pedidos a medianoche en ese día y en el siguiente, de modo que los dos bordes del rango quedan bajo prueba.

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
Sort  (cost=24400.19..24412.69 rows=5000 width=22) (actual time=63.371..63.398 rows=1069.00 loops=1)
  ...
  Buffers: shared hit=9093
  ->  Seq Scan on orders  (cost=0.00..24093.00 rows=5000 width=22) (actual time=0.070..63.231 rows=1069.00 loops=1)
        Filter: ((created_at)::date = '2024-01-01'::date)
        Rows Removed by Filter: 998931
```

Recorre toda la tabla aunque el índice exista.

## El arreglo

No hay DDL. La consulta se escribe como un rango, desde el inicio del día hasta antes del inicio del siguiente:

```sql
SELECT id, customer_id, total FROM shop.orders WHERE created_at >= @day::timestamptz AND created_at < (@day + 1)::timestamptz ORDER BY id
```

Las dos consultas interpretan «día» en la zona de la sesión: `::date` corta el instante en esa zona y `@day::timestamptz` toma la medianoche en esa misma zona. Por eso dan lo mismo en cualquier zona horaria. Lo que cambia con la zona es qué día de negocio se está pidiendo. La sesión fija `TimeZone = 'UTC'` por reproducibilidad: el mismo día da las mismas filas en cualquier máquina.

El borde importa. Un pedido de medianoche del día pedido tiene que entrar, y uno de medianoche del día siguiente tiene que quedar fuera. Por eso el rango es cerrado abajo (`>=`) y abierto arriba (`<`). La prueba del caso falla si se escribe con `<=` arriba o con `>` abajo, porque entonces cambia el número de filas.

Plan de la consulta rápida, recortado:

```text
Sort  (cost=3094.83..3097.47 rows=1054 width=22) (actual time=0.386..0.410 rows=1069.00 loops=1)
  ...
  Buffers: shared hit=1011
  ->  Bitmap Heap Scan on orders  (cost=23.23..3041.91 rows=1054 width=22) (actual time=0.108..0.332 rows=1069.00 loops=1)
        ...
        Heap Blocks: exact=1006
        ...
        ->  Bitmap Index Scan on ix_orders_created_at  (cost=0.00..22.97 rows=1054 width=0) (actual time=0.049..0.049 rows=1069.00 loops=1)
```

Usa el índice, pero casi lee una página de la tabla por cada fila (`Heap Blocks: exact=1006` para 1069 filas): los pedidos de un día están repartidos por toda la tabla. Por eso lee más bloques de los que se esperaría de una búsqueda por índice.

## Lo que cuesta

Nada en disco: usa el índice que ya existía. El costo está en la consulta: es más larga, y quien la edite tiene que acordarse de no volver a convertir la columna.

## Cuándo no aplica

- Si el «día» del negocio no es el de UTC, hay que fijar la zona de la sesión en la del negocio, o calcular los límites del rango en esa zona.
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
