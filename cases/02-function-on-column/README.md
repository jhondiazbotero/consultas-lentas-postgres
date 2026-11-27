# Caso 02: Función sobre la columna

## Qué pide la pantalla

El inicio de sesión busca a la persona por su correo, y ella lo escribió en mayúsculas. La búsqueda tiene que encontrarla igual.

## La consulta lenta

La consulta compara `lower(email)` con `lower(@email)`, para no distinguir mayúsculas.

```sql
SELECT id, email, full_name FROM shop.customers WHERE lower(email) = lower(@email) ORDER BY id
```

## Por qué es lenta

La tabla ya tiene un índice sobre `email` (por la restricción `UNIQUE`), pero guarda el correo tal como se escribió, no en minúsculas. Como la columna pasa por `lower()`, ese índice no sirve y PostgreSQL lee todos los clientes. Plan de la consulta lenta, recortado:

```text
Sort  (cost=5628.83..5631.33 rows=1000 width=61) (actual time=33.561..33.563 rows=1.00 loops=1)
  ...
  Buffers: shared hit=2579
  ->  Seq Scan on customers  (cost=0.00..5579.00 rows=1000 width=61) (actual time=16.407..33.554 rows=1.00 loops=1)
        Filter: (lower(email) = 'mateo.rodriguez100001@example.com'::text)
        Rows Removed by Filter: 199999
```

Descarta casi todas las filas para devolver una.

## El arreglo

Un índice de expresión sobre el mismo `lower(email)` que usa la consulta:

```sql
CREATE INDEX ix_customers_email_lower ON shop.customers (lower(email));
```

La consulta no cambia. Plan de la consulta rápida, recortado:

```text
Sort  (cost=8.45..8.45 rows=1 width=61) (actual time=0.006..0.006 rows=1.00 loops=1)
  ...
  Buffers: shared hit=4
  ->  Index Scan using ix_customers_email_lower on customers  (cost=0.42..8.44 rows=1 width=61) (actual time=0.005..0.005 rows=1.00 loops=1)
        Index Cond: (lower(email) = 'mateo.rodriguez100001@example.com'::text)
```

Ahora la fila se encuentra por el índice. Para que lo use, la consulta tiene que escribir la expresión igual que el índice.

## Lo que cuesta

El índice guarda un valor calculado por cada cliente, ocupa espacio como cualquier otro y se actualiza cuando cambia el correo. Tamaño y tiempo de creación están en la medición de abajo. Es un índice pequeño y la búsqueda por correo es de las más frecuentes, así que el costo se paga rápido.

## Cuándo no aplica

- Si los correos ya se guardan normalizados (en minúsculas), se pueden comparar directamente con el índice que ya existe.
- Si la tabla es pequeña, el recorrido completo no pesa.
- Si la búsqueda se vuelve más flexible (por ejemplo, sin tildes), un índice sobre `lower(email)` ya no alcanza.

## Medición

<!-- measured:start -->
| Medida | Lenta | Rápida |
|---|---|---|
| Mediana | 33.04 ms | 0.013 ms |
| Mínimo – máximo | 32.25 – 34.69 ms | 0.009 – 0.016 ms |
| Bloques leídos | 2,579 | 4 |
| Filas devueltas | 1 | 1 |

Arreglo: 251.94 ms, índice `ix_customers_email_lower` de 10.1 MB.

Mismo resultado: sí
<!-- measured:end -->
