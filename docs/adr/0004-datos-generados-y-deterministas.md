# 0004. Datos generados y deterministas

Estado: aceptada.

## Contexto

Comparar una consulta lenta con una rápida pide los mismos datos en cada corrida, en cada máquina y en el CI. Con datos reales el proyecto tendría un problema de privacidad y no se podría publicar. Con datos aleatorios sin semilla, cada siembra daría distribuciones distintas y los planes cambiarían de una corrida a otra.

## Decisión

La función `shop.seed(p_customers, p_products, p_orders)` genera todo en SQL, por conjuntos, en [`db/seed.sql`](../../db/seed.sql):

- Llama a `setseed` con un valor fijo antes de generar, así `random()` da la misma secuencia.
- Fija `max_parallel_workers_per_gather = 0` y `TimeZone = 'UTC'` dentro de la función, para que el orden de las filas y las fechas no dependan de la sesión.
- Tiene dos escalas: `ci`, pequeña, para las pruebas y el CI, y `full`, de un millón de pedidos, para la medición.
- El comando `seed` termina con `VACUUM ANALYZE`, porque el mapa de visibilidad y las estadísticas hacen falta para los index-only scans y para que los planes sean los esperados.

Las pruebas comprueban que dos bases sembradas por separado dan el mismo hash de contenido y que sembrar dos veces seguidas en la misma base da el mismo resultado que una.

## Consecuencias

- Cualquiera puede repetir la medición con los mismos datos. Los parámetros de cada caso salen de los datos con `params.sql`, no de valores escritos a mano.
- Los casos dependen de la distribución generada: por ejemplo, con pocos pedidos por cliente el caso 01 termina en un `Bitmap Heap Scan` y no en un `Index Scan`. Cambiar el generador cambia los datos y obliga a volver a medir.
- La igualdad de contenido está comprobada con PostgreSQL 18.7, la versión fijada en el [ADR 0001](0001-postgresql-fijado-en-compose-pruebas-y-ci.md).
- `seed` borra y vuelve a crear el esquema `shop`: solo se apunta a una base de pruebas.
