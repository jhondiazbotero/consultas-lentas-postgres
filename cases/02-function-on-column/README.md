# Caso 02: función sobre la columna

Pantalla: el inicio de sesión busca a la persona por su correo, y ella lo escribió en mayúsculas.
Problema: la consulta compara `lower(email) = lower(@email)`; como la columna pasa por una función, un índice común sobre `email` no se puede usar y PostgreSQL recorre toda la tabla `customers`.
Arreglo: un índice de expresión `ix_customers_email_lower` sobre `lower(email)`; la consulta no cambia y ahora encuentra la fila por el índice.
Las cifras medidas se agregan al final del proyecto (documento provisional).

## Medición

<!-- measured:start -->
| Medida | Lenta | Rápida |
|---|---|---|
| Mediana | 34.19 ms | 0.012 ms |
| Mínimo – máximo | 32.74 – 36.54 ms | 0.007 – 0.015 ms |
| Bloques leídos | 2,579 | 4 |
| Filas devueltas | 1 | 1 |

Arreglo: 255.20 ms, índice `ix_customers_email_lower` de 10.1 MB.

Mismo resultado: sí
<!-- measured:end -->
