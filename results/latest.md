# Informe de consultas lentas

- Fecha (UTC): 2026-11-27 03:16:41
- PostgreSQL: 18.7 (Debian 18.7-1.pgdg12+5)
- Escala: 200,000 clientes, 20,000 productos, 1,000,000 pedidos, 2,998,563 líneas de pedido
- Máquina: Ubuntu 26.04.1 LTS, 14 procesadores, CPU: Intel(R) Core(TM) Ultra 5 245KF, memoria: 15.5 GB
- Ajustes de sesión: `TimeZone = 'UTC'`, `jit = off`, `max_parallel_workers_per_gather = 0`
- Calentamiento: 2 ejecuciones; corridas medidas: 10 (se reporta la mediana)

| Caso | Lenta (mediana) | Rápida (mediana) | Veces más rápida | Bloques lenta → rápida | Arreglo (tiempo · tamaño) | Mismo resultado |
|---|---|---|---|---|---|---|
| 01 · Llave foránea sin índice | 23.26 ms | 0.024 ms | 989.6× | 9,093 → 22 | 351.62 ms · 38.7 MB | Sí |
| 02 · Función sobre la columna | 33.04 ms | 0.013 ms | 2,447.3× | 2,579 → 4 | 251.94 ms · 10.1 MB | Sí |
| 03 · Fecha convertida en la condición | 61.81 ms | 0.429 ms | 144.1× | 9,093 → 1,011 | — | Sí |
| 04 · Comodín al inicio del texto | 61.81 ms | 1.96 ms | 31.5× | 2,579 → 509 | 380.70 ms · 8.4 MB | Sí |
| 05 · Paginación profunda con OFFSET | 349.37 ms | 0.024 ms | 14,557.1× | 903,412 → 53 | — | Sí |
| 06 · Subconsultas que se repiten por cada fila | 155.99 ms | 88.89 ms | 1.8× | 483,707 → 7,106 | — | Sí |
| 07 · Índice que trae todo lo que pide la consulta | 0.073 ms | 0.013 ms | 5.4× | 142 → 5 | 1,229.76 ms · 141.8 MB | Sí |
| 08 · Índice parcial para la cola de pendientes | 29.45 ms | 0.035 ms | 841.3× | 9,093 → 102 | 42.58 ms · 632.0 kB | Sí |
