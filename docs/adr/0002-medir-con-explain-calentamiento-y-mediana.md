# 0002. Medir con EXPLAIN (ANALYZE, BUFFERS, TIMING OFF), calentamiento y mediana de 10

Estado: aceptada.

## Contexto

Cronometrar desde la aplicación mezcla cosas que no son la consulta: la red, la conversión de las filas y el reloj del cliente. La primera ejecución de una consulta también trae costos que las siguientes no tienen. Y una sola corrida de una consulta que tarda centésimas de milisegundo no dice nada: el ruido es del mismo tamaño que la medida.

## Decisión

Cada consulta se mide con `EXPLAIN (ANALYZE, BUFFERS, TIMING OFF, FORMAT JSON)`, y se toma el tiempo de ejecución que reporta el servidor y los bloques leídos.

- `TIMING OFF` evita que `EXPLAIN` lea el reloj en cada nodo del plan, algo que distorsiona las consultas muy cortas. El tiempo total se mantiene.
- Antes de medir hay 2 ejecuciones de calentamiento que se descartan.
- Se hacen 10 corridas medidas y se reporta la mediana. El mínimo y el máximo salen en el informe, para ver la dispersión.
- La sesión fija `jit = off`, `max_parallel_workers_per_gather = 0` y `TimeZone = 'UTC'`, para que los números no dependan de los valores por defecto del servidor ni de los núcleos de la máquina.
- El plan en texto de cada consulta se guarda en `results/plans/`.

## Consecuencias

- La medición es de caché caliente, de una sola conexión y de una sola máquina, y mide el tiempo del servidor, no el del cliente. El README lo dice.
- La mediana resiste una corrida atípica, pero no arregla el ruido de las consultas de centésimas de milisegundo: el «veces más rápida» de esas consultas varía mucho entre corridas. Las conclusiones se apoyan en los bloques leídos, que no cambian entre corridas.

## Alternativas descartadas

- Un promedio: una corrida atípica lo mueve.
- Una sola corrida: no dice si el resultado es repetible.
- Cronometrar en el cliente: sumaría la red y la lectura de las filas a algo que solo se quiere comparar entre dos consultas.
