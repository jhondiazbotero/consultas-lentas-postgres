# 0006. Las cifras de la documentación se generan desde los resultados

Estado: aceptada.

## Contexto

Un README con cifras escritas a mano se desactualiza en la primera medición nueva, o se redondea hacia lo que se quería mostrar. En un proyecto cuyo tema es medir, eso le quita valor a todo lo demás.

## Decisión

Los números de la documentación salen de `results/latest.json`, que escribe `run`:

- `docs` llena las tablas entre los marcadores `<!-- results:start -->` y `<!-- results:end -->` del README principal, y entre `<!-- measured:start -->` y `<!-- measured:end -->` en el de cada caso. También escribe `results/chart.svg` y `results/latest.md`.
- `docs --check` no escribe nada: sale con código 1 si alguno de esos archivos no coincide con el JSON.
- El CI corre `docs --check` en el job de construcción y pruebas. Si alguien edita a mano una cifra entre marcadores, o cambia `results/` sin correr `docs`, el CI falla.
- Fuera de los marcadores no hay cifras de la medición vigente. El texto solo cita datos que se pueden ver en `results/plans/` (nodos y filas). La sección de tropiezos del README cita cifras de corridas anteriores, marcadas como tales, que no están en el repo.

## Consecuencias

- Volver a medir es `run`, `docs` y un commit; las tablas y el gráfico se actualizan juntos.
- Los marcadores no se tocan a mano. El texto de al lado puede explicar, pero no repetir una cifra.
- El formato de las tablas vive en código (`DocsWriter`) y tiene pruebas.
- Una medición hecha en otra máquina reemplaza la anterior entera: el informe guarda la máquina, la versión de PostgreSQL y la fecha.
