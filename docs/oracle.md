# Y en Oracle

Esta es una guía de equivalencias escrita, no medida: los planes y los costos de Oracle cambian con la versión y la configuración, y en este proyecto solo se mide PostgreSQL. Cada punto dice cómo se plantearía el mismo caso, sin prometer una cifra.

## 01 · Llave foránea sin índice

Oracle tampoco crea índices para las llaves foráneas. Además, sin índice en la llave foránea, borrar o actualizar la llave del padre toma un candado sobre la tabla hija mientras dura la sentencia.

## 02 · Función sobre la columna

Se resuelve con un índice basado en función:

```sql
CREATE INDEX ix_customers_email_lower ON customers (LOWER(email));
```

## 03 · Fecha convertida

`TRUNC(created_at) = :day` tiene el mismo problema, porque aplica una función a la columna. El arreglo es un rango, `created_at >= :day AND created_at < :day + 1`, o un índice basado en función sobre `TRUNC(created_at)`.

## 04 · Comodín al inicio

Oracle no trae trigramas nativos. Oracle Text, con un índice `CONTEXT` y el operador `CONTAINS`, resuelve búsquedas de texto, pero con otra sintaxis y otra semántica que `ILIKE '%…%'`: no es un reemplazo directo.

## 05 · Paginación profunda

`OFFSET n ROWS FETCH NEXT 50 ROWS ONLY` (de 12c en adelante) también recorre y descarta las filas del desplazamiento, igual que `OFFSET` en PostgreSQL. Oracle no compara tuplas con `>`, así que la paginación por llave se escribe con la condición expandida:

```sql
created_at > :c OR (created_at = :c AND id > :id)
```

## 06 · Subconsultas por fila

Oracle tiene un caché de subconsultas escalares, que puede disimular el problema cuando los valores se repiten. La reescritura con `JOIN` y `GROUP BY` es la misma.

## 07 · Índice que cubre

No existe `INCLUDE`. Se usa un índice compuesto con todas las columnas, `(product_id, order_id, quantity, unit_price)`, y Oracle responde sin ir a la tabla.

## 08 · Índice parcial

Oracle no tiene índices parciales como los de PostgreSQL. Se imita con un índice basado en función que devuelve nulo para lo que no interesa, y Oracle no indexa las filas con todas las columnas nulas:

```sql
CREATE INDEX ix_orders_pending_created ON orders (CASE WHEN status = 'pending' THEN created_at END);
```

La consulta tiene que usar la misma expresión.
