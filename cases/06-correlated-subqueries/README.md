# Caso 06: subconsultas que se repiten por cada fila

Reporte: la lista de clientes de un país con cuántos pedidos tiene cada uno y la fecha de su último pedido.
Problema: cada subconsulta correlacionada se ejecuta una vez por cliente, dos veces por fila; es el «N+1» de las aplicaciones, pero dentro de SQL. La llave foránea ya tiene índice y aun así es lenta, porque son muchas búsquedas pequeñas repetidas.
Arreglo: un solo `LEFT JOIN` con `GROUP BY`, que lee los pedidos una vez y calcula las dos columnas juntas.
No hay DDL: cambia la consulta. El cliente sin pedidos sale con 0 y fecha nula en las dos versiones, por eso se usa `count(o.id)` y no `count(*)`.
Las cifras medidas se agregan al final del proyecto (documento provisional).
