# Laboratorio de consultas lentas en PostgreSQL

Proyecto de portafolio: una tienda en línea con datos generados y consultas lentas que se arreglan una a una.
Cada caso mide la versión lenta y la rápida con `EXPLAIN (ANALYZE, BUFFERS)` y comprueba que devuelven lo mismo.
Base de datos: PostgreSQL 18, con un ejecutor en .NET 10.
Estado: en construcción.

## Medición

<!-- results:start -->
Medido el 2026-11-27 02:23:26 UTC con PostgreSQL 18.7 (Debian 18.7-1.pgdg12+5), sobre 200,000 clientes, 20,000 productos, 1,000,000 pedidos, 2,998,563 líneas de pedido, en Ubuntu 26.04.1 LTS, 14 procesadores, CPU: Intel(R) Core(TM) Ultra 5 245KF, memoria: 15.5 GB.

| Caso | Lenta (mediana) | Rápida (mediana) | Veces más rápida | Bloques lenta → rápida | Arreglo (tiempo · tamaño) | Mismo resultado |
|---|---|---|---|---|---|---|
| 01 · Llave foránea sin índice | 23.45 ms | 0.015 ms | 1,617.3× | 9,093 → 7 | 339.26 ms · 38.7 MB | Sí |
| 02 · Función sobre la columna | 34.19 ms | 0.012 ms | 2,849.3× | 2,579 → 4 | 255.20 ms · 10.1 MB | Sí |
| 03 · Fecha convertida en la condición | 61.93 ms | 0.522 ms | 118.6× | 9,093 → 1,025 | — | Sí |
| 04 · Comodín al inicio del texto | 60.51 ms | 2.39 ms | 25.3× | 2,579 → 493 | 389.18 ms · 8.4 MB | Sí |
| 05 · Paginación profunda con OFFSET | 393.34 ms | 0.030 ms | 13,111.3× | 903,411 → 53 | — | Sí |
| 06 · Subconsultas que se repiten por cada fila | 157.48 ms | 89.53 ms | 1.8× | 483,707 → 7,106 | — | Sí |
| 07 · Índice que trae todo lo que pide la consulta | 0.081 ms | 0.015 ms | 5.2× | 142 → 5 | 1,462.49 ms · 141.8 MB | Sí |
| 08 · Índice parcial para la cola de pendientes | 28.41 ms | 0.037 ms | 768.0× | 9,093 → 102 | 43.08 ms · 632.0 kB | Sí |
<!-- results:end -->
