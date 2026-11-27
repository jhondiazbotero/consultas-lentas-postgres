# Caso 06: subconsultas que se repiten por cada fila

Reporte: la lista de clientes de un país con cuántos pedidos tiene cada uno y la fecha de su último pedido.
Problema: cada subconsulta correlacionada se ejecuta una vez por cliente, dos veces por fila; es el «N+1» de las aplicaciones, pero dentro de SQL. El índice `(customer_id, created_at)` ya existe y aun así son decenas de miles de búsquedas pequeñas.
Arreglo: un solo `LEFT JOIN` con `GROUP BY`, que recorre el índice una vez y calcula las dos columnas juntas.
Detalle que importa: se cuenta `count(o.customer_id)` y no `count(o.id)`. Con `o.id` la consulta necesita leer la tabla y no le basta el índice. El cliente sin pedidos sale con 0 y fecha nula en las dos versiones.
Las cifras medidas se agregan al final del proyecto (documento provisional).
