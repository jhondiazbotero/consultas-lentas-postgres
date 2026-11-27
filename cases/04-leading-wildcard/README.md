# Caso 04: comodín al inicio del texto

Pantalla: un buscador de clientes por nombre que encuentra el texto escrito en cualquier parte del nombre.
Problema: `ILIKE '%sebastián vega%'` empieza con comodín, así que un índice B-tree común no sirve y PostgreSQL lee toda la tabla `customers` comparando cada nombre.
Arreglo: la extensión `pg_trgm` y un índice GIN con `gin_trgm_ops` sobre `full_name`, que guarda trozos de tres letras y permite buscar el texto en cualquier posición.
La consulta no cambia; el índice cuesta espacio y tiempo de escritura, y ese costo se mide aparte.
Las cifras medidas se agregan al final del proyecto (documento provisional).
