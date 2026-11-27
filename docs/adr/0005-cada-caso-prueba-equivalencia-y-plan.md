# 0005. Cada caso prueba que devuelve lo mismo y que el plan es el que dice

Estado: aceptada.

## Contexto

Un arreglo que cambia lo que devuelve la consulta no es un arreglo. Y un README que dice «ahora usa el índice» deja de ser cierto en cuanto el planificador cambia de idea, sin que nadie se entere.

## Decisión

Cada caso se comprueba con tres reglas. Las dos primeras corren en las pruebas de integración (`CaseTests`, sobre su propia base a escala `ci`) y en cada corrida de `run`; la tercera solo en las pruebas:

1. La consulta rápida devuelve las mismas filas que la lenta. `ResultComparer` compara en orden si el caso lo pide (`ordered`) y como conjunto si no, y trata igual los decimales de distinta escala.
2. Los planes tienen los nodos que `case.json` espera: por ejemplo, `Seq Scan` sobre `orders` en la lenta e `Index Scan` con un índice concreto en la rápida. El caso 05 no tiene expectativa para la lenta, porque usa el índice que ya existía: la delatan los bloques.
3. La lenta lee más bloques que la rápida (`Shared Hit` más `Shared Read`). Esta regla no depende del reloj, así que no se mueve con el ruido de la máquina. `run` no la revisa: solo informa los bloques.

Si un caso no pasa las dos primeras, `run` sale con código 1 y lo dice.

## Consecuencias

- Si el planificador cambia, la prueba falla y alguien tiene que decidir: ajustar el caso o aceptar el plan nuevo. Eso ya ocurrió con dos casos, y las dos veces la causa estaba en el esquema o en el contenedor de pruebas, no en el SQL (ver «Lo que salió mal en el camino» en el [README](../../README.md)).
- Las expectativas son de nodos, no de costos: sobreviven a los cambios pequeños del planificador.
- Una prueba de integración por caso necesita Docker.
