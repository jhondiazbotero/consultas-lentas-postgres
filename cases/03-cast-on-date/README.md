# Caso 03: fecha convertida en la condición

Reporte: los pedidos de un día concreto.
Problema: el índice sobre `created_at` ya existe, pero la condición `created_at::date = @day` convierte la columna en cada fila, así que el índice no sirve y se recorre toda la tabla `orders`.
Arreglo: no hay DDL; se reescribe la consulta como un rango, `created_at >= día` y `created_at < día + 1`, que sí aprovecha el índice.
La equivalencia vale porque la sesión fija `TimeZone = 'UTC'`: en otra zona horaria el «día» de `::date` y el del rango no coincidirían.
Las cifras medidas se agregan al final del proyecto (documento provisional).

## Medición

<!-- measured:start -->
| Medida | Lenta | Rápida |
|---|---|---|
| Mediana | 61.93 ms | 0.522 ms |
| Mínimo – máximo | 60.84 – 64.68 ms | 0.447 – 0.801 ms |
| Bloques leídos | 9,093 | 1,025 |
| Filas devueltas | 1,083 | 1,083 |

Mismo resultado: sí
<!-- measured:end -->
