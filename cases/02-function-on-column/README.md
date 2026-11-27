# Caso 02: función sobre la columna

Pantalla: el inicio de sesión busca a la persona por su correo, y ella lo escribió en mayúsculas.
Problema: la consulta compara `lower(email) = lower(@email)`; como la columna pasa por una función, un índice común sobre `email` no se puede usar y PostgreSQL recorre toda la tabla `customers`.
Arreglo: un índice de expresión `ix_customers_email_lower` sobre `lower(email)`; la consulta no cambia y ahora encuentra la fila por el índice.
Las cifras medidas se agregan al final del proyecto (documento provisional).
