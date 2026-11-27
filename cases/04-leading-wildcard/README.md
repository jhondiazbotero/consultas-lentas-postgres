# Caso 04: Comodín al inicio del texto

## Qué pide la pantalla

Un buscador de clientes por nombre que encuentra el texto escrito en cualquier parte del nombre. Para medir se busca el nombre y el primer apellido del cliente que está en la mitad de la tabla, en minúsculas y entre `%`.

## La consulta lenta

La consulta busca con comodín al inicio del patrón:

```sql
SELECT id, full_name FROM shop.customers WHERE full_name ILIKE @pattern ORDER BY id
```

## Por qué es lenta

Un índice B-tree ordena los textos de izquierda a derecha, y un patrón que empieza con `%` no tiene un inicio por donde entrar. PostgreSQL compara cada nombre. Plan de la consulta lenta, recortado:

```text
Sort  (cost=5079.43..5079.48 rows=20 width=30) (actual time=60.450..60.458 rows=235.00 loops=1)
  ...
  Buffers: shared hit=2579
  ->  Seq Scan on customers  (cost=0.00..5079.00 rows=20 width=30) (actual time=0.396..60.395 rows=235.00 loops=1)
        Filter: (full_name ~~* '%mateo rodríguez%'::text)
        Rows Removed by Filter: 199765
```

Lee toda la tabla y descarta casi todo.

## El arreglo

La extensión `pg_trgm` y un índice GIN sobre el nombre. Guarda trozos de tres letras de cada texto, y con ellos encuentra el patrón en cualquier posición:

```sql
CREATE EXTENSION IF NOT EXISTS pg_trgm;
CREATE INDEX ix_customers_full_name_trgm ON shop.customers USING gin (full_name gin_trgm_ops);
```

La consulta rápida es idéntica a la lenta. Plan de la consulta rápida, recortado:

```text
Sort  (cost=322.75..322.80 rows=20 width=30) (actual time=2.033..2.039 rows=235.00 loops=1)
  ...
  Buffers: shared hit=509
  ->  Bitmap Heap Scan on customers  (cost=247.35..322.31 rows=20 width=30) (actual time=1.668..2.015 rows=235.00 loops=1)
        Recheck Cond: (full_name ~~* '%mateo rodríguez%'::text)
        Rows Removed by Index Recheck: 225
        ...
        ->  Bitmap Index Scan on ix_customers_full_name_trgm  (cost=0.00..247.34 rows=20 width=0) (actual time=1.639..1.639 rows=460.00 loops=1)
```

El índice devuelve candidatos y la tabla confirma cuáles coinciden (por eso aparece `Rows Removed by Index Recheck`). Aun así, lee una fracción de lo que leía la consulta lenta.

## Lo que cuesta

Un índice GIN pesa bastante y es más lento de actualizar que un B-tree: cada cliente nuevo o cada cambio de nombre escribe varios trozos. Tamaño y tiempo de creación están en la medición de abajo. Además `pg_trgm` es una extensión que hay que instalar y mantener.

## Cuándo no aplica

- Con patrones de una o dos letras no hay un trozo de tres para buscar, y el índice no ayuda.
- Si la tabla es pequeña, el recorrido completo basta.
- Si la tabla recibe muchas escrituras sobre el nombre, el índice GIN se paga en cada una.

## Medición

<!-- measured:start -->
| Medida | Lenta | Rápida |
|---|---|---|
| Mediana | 61.81 ms | 1.96 ms |
| Mínimo – máximo | 58.87 – 63.19 ms | 1.89 – 2.56 ms |
| Bloques leídos | 2,579 | 509 |
| Filas devueltas | 235 | 235 |

Arreglo: 380.70 ms, índice `ix_customers_full_name_trgm` de 8.4 MB.

Mismo resultado: sí
<!-- measured:end -->
