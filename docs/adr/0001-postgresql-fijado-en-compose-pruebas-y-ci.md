# 0001. PostgreSQL 18.7 fijado en compose, pruebas y CI

Estado: aceptada.

## Contexto

Los planes de ejecución dependen de la versión del servidor. Con otra versión, el planificador puede elegir otro nodo, estimar otras filas o leer otros bloques, y el README de un caso dejaría de describir lo que alguien ve en su máquina. Las medianas de la documentación también son de una versión concreta.

## Decisión

El proyecto usa la imagen `postgres:18.7-bookworm`, con la versión completa, en los tres sitios donde corre una base:

- [`docker-compose.yml`](../../docker-compose.yml), para quien repite la medición.
- [`PostgresFixture.cs`](../../tests/QueryLab.IntegrationTests/PostgresFixture.cs), para las pruebas con Testcontainers.
- [`ci.yml`](../../.github/workflows/ci.yml), para el servicio de PostgreSQL del job que corre los casos.

El informe de cada medición guarda la versión exacta del servidor.

## Consecuencias

- Subir de versión se hace a mano, en los tres archivos a la vez, y obliga a volver a medir (`run` y `docs`) y a revisar los README de los casos: un plan distinto puede cambiar lo que dicen.
- Dependabot no tiene entrada de Docker. Una actualización automática de la imagen cambiaría los planes sin que nadie lo decidiera.
- Quien use otro PostgreSQL puede obtener planes distintos. El README lo avisa.

## Alternativas descartadas

- Una etiqueta flotante (`postgres:18`): cada descarga nueva podría traer otro menor y mover los planes.
- Una versión distinta en pruebas y en compose: las pruebas comprobarían planes que el lector no ve.
