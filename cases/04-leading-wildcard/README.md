# Caso 04: comodín al inicio del texto

Pantalla: un buscador de clientes por nombre que encuentra el texto escrito en cualquier parte del nombre.
Problema: `ILIKE '%sebastián vega%'` empieza con comodín, así que un índice B-tree común no sirve y PostgreSQL lee toda la tabla `customers` comparando cada nombre.
Arreglo: la extensión `pg_trgm` y un índice GIN con `gin_trgm_ops` sobre `full_name`, que guarda trozos de tres letras y permite buscar el texto en cualquier posición.
La consulta no cambia; el índice cuesta espacio y tiempo de escritura, y ese costo se mide aparte.
Las cifras medidas se agregan al final del proyecto (documento provisional).

## Medición

<!-- measured:start -->
| Medida | Lenta | Rápida |
|---|---|---|
| Mediana | 60.51 ms | 2.39 ms |
| Mínimo – máximo | 59.17 – 73.77 ms | 2.18 – 2.82 ms |
| Bloques leídos | 2,579 | 493 |
| Filas devueltas | 224 | 224 |

Arreglo: 389.18 ms, índice `ix_customers_full_name_trgm` de 8.4 MB.

Mismo resultado: sí
<!-- measured:end -->
