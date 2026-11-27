# Caso 05: paginación profunda con OFFSET

Pantalla: el listado de pedidos por fecha, y alguien salta a una página muy avanzada (cerca del 90 % del recorrido).
Problema: `OFFSET` no salta filas, las lee y las descarta; entre más profunda la página, más trabajo, aunque el índice `(created_at, id)` ya exista para ese orden. El plan de la consulta lenta cambia con la escala, así que el caso se apoya en los bloques leídos.
Arreglo: paginación por llave, `WHERE (created_at, id) > (última fecha, último id)`, que entra directo al índice en la posición de la página anterior.
No hay DDL: cambia la consulta y la pantalla debe recordar la última fila vista en lugar del número de página.
Las cifras medidas se agregan al final del proyecto (documento provisional).

## Medición

<!-- measured:start -->
| Medida | Lenta | Rápida |
|---|---|---|
| Mediana | 393.34 ms | 0.030 ms |
| Mínimo – máximo | 378.96 – 448.58 ms | 0.018 – 0.037 ms |
| Bloques leídos | 903,411 | 53 |
| Filas devueltas | 50 | 50 |

Mismo resultado: sí
<!-- measured:end -->
