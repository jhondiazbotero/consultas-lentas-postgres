# Consultas lentas en PostgreSQL

Ocho consultas que se ponen lentas en cualquier sistema, cada una con su arreglo, su medición y la prueba de que el arreglo devuelve lo mismo.

[![CI](https://github.com/jhondiazbotero/consultas-lentas-postgres/actions/workflows/ci.yml/badge.svg)](https://github.com/jhondiazbotero/consultas-lentas-postgres/actions/workflows/ci.yml)

## Qué es

Una tienda en línea inventada, con clientes, productos y pedidos, y un millón de pedidos generados. Sobre esos datos viven ocho pantallas o reportes que cualquiera ha visto ponerse lentos: buscar a alguien por correo, abrir los pedidos de un cliente, saltar a la página 900 de un listado, mostrar la cola de pendientes.

Para cada una el proyecto trae cuatro cosas: la consulta lenta, el arreglo, la medición de las dos versiones y la prueba de que la versión arreglada devuelve exactamente las mismas filas. Los datos son falsos y salen siempre iguales, así que cualquiera puede repetir la medición en su máquina. El 1 % de los pedidos se carga solo con fecha, a las 00:00:00, como pasa en los sistemas reales con pedidos cargados sin hora, y el caso 03 lo usa.

## Lo que muestra este proyecto

- Un núcleo de medición que corre cada caso paso a paso, toma la mediana de varias corridas y lee el plan de ejecución. Ver [`CaseRunner.cs`](src/QueryLab.Core/CaseRunner.cs).
- Una comparación de resultados que respeta el orden cuando el caso lo pide, trata igual `1.5` y `1.50`, y no confunde un nulo con un texto vacío. Compara valores, no nombres de columna. Ver [`ResultComparer.cs`](src/QueryLab.Core/ResultComparer.cs).
- Pruebas por caso con PostgreSQL real levantado con Testcontainers: mismas filas, plan esperado y la lenta lee más bloques que la rápida. Ver [`CaseTests.cs`](tests/QueryLab.IntegrationTests/CaseTests.cs).
- Datos generados de forma determinista, con el mismo contenido en cualquier base. Ver [`seed.sql`](db/seed.sql).
- Documentación que se llena sola desde los resultados: las tablas, el gráfico y las cifras de cada caso salen de `results/latest.json`. Ver [`DocsCommand.cs`](src/QueryLab.Runner/DocsCommand.cs).
- CI que construye, prueba, corre los casos a escala pequeña y falla si la documentación no coincide con los resultados. Ver [`ci.yml`](.github/workflows/ci.yml).

## Resultados

![Mediana de tiempo por consulta, lenta contra rápida, en escala logarítmica](results/chart.svg)

<!-- results:start -->
Medido el 2026-11-27 03:16:41 UTC con PostgreSQL 18.7 (Debian 18.7-1.pgdg12+5), sobre 200,000 clientes, 20,000 productos, 1,000,000 pedidos, 2,998,563 líneas de pedido, en Ubuntu 26.04.1 LTS, 14 procesadores, CPU: Intel(R) Core(TM) Ultra 5 245KF, memoria: 15.5 GB.

| Caso | Lenta (mediana) | Rápida (mediana) | Veces más rápida | Bloques lenta → rápida | Arreglo (tiempo · tamaño) | Mismo resultado |
|---|---|---|---|---|---|---|
| 01 · Llave foránea sin índice | 23.26 ms | 0.024 ms | 989.6× | 9,093 → 22 | 351.62 ms · 38.7 MB | Sí |
| 02 · Función sobre la columna | 33.04 ms | 0.013 ms | 2,447.3× | 2,579 → 4 | 251.94 ms · 10.1 MB | Sí |
| 03 · Fecha convertida en la condición | 61.81 ms | 0.429 ms | 144.1× | 9,093 → 1,011 | — | Sí |
| 04 · Comodín al inicio del texto | 61.81 ms | 1.96 ms | 31.5× | 2,579 → 509 | 380.70 ms · 8.4 MB | Sí |
| 05 · Paginación profunda con OFFSET | 349.37 ms | 0.024 ms | 14,557.1× | 903,412 → 53 | — | Sí |
| 06 · Subconsultas que se repiten por cada fila | 155.99 ms | 88.89 ms | 1.8× | 483,707 → 7,106 | — | Sí |
| 07 · Índice que trae todo lo que pide la consulta | 0.073 ms | 0.013 ms | 5.4× | 142 → 5 | 1,229.76 ms · 141.8 MB | Sí |
| 08 · Índice parcial para la cola de pendientes | 29.45 ms | 0.035 ms | 841.3× | 9,093 → 102 | 42.58 ms · 632.0 kB | Sí |
<!-- results:end -->

Cómo leer la tabla. Los bloques leídos son los mismos en cada corrida, los milisegundos no. En consultas de centésimas de milisegundo, el «veces más rápida» baila mucho: el caso 01 salió 2,682.7× más rápido en una corrida anterior y 1,617.3× en otra, también anterior, en la misma máquina y con los mismos datos entre ellas. Ninguna de las dos es la de la tabla de arriba, que es de otra corrida. Por eso las conclusiones de cada caso se apoyan en los bloques y en el plan, y el tiempo sirve para ver el orden de magnitud.

El detalle completo está en [`results/latest.md`](results/latest.md), y los planes de cada consulta, lenta y rápida, en [`results/plans/`](results/plans).

## Los ocho casos

| Caso | Qué pide la pantalla | Qué lo arregla |
|---|---|---|
| [01 · Llave foránea sin índice](cases/01-missing-fk-index) | Los últimos 10 pedidos de un cliente | Un índice `(customer_id, created_at DESC, id DESC)` |
| [02 · Función sobre la columna](cases/02-function-on-column) | Encontrar a alguien por su correo, sin importar mayúsculas | Un índice sobre `lower(email)` |
| [03 · Fecha convertida en la condición](cases/03-cast-on-date) | Los pedidos de un día | Escribir la condición como rango, sobre un índice que ya existe |
| [04 · Comodín al inicio del texto](cases/04-leading-wildcard) | Buscar clientes por cualquier parte del nombre | `pg_trgm` y un índice GIN |
| [05 · Paginación profunda con OFFSET](cases/05-deep-offset) | Saltar a una página muy avanzada de los pedidos | Paginar por llave en lugar de `OFFSET` |
| [06 · Subconsultas que se repiten por cada fila](cases/06-correlated-subqueries) | Clientes de un país con su número de pedidos y la fecha del último | Un solo `JOIN` con `GROUP BY` |
| [07 · Índice que trae todo lo que pide la consulta](cases/07-covering-index) | Las líneas de pedido de un producto | Un índice con `INCLUDE` que responde sin ir a la tabla |
| [08 · Índice parcial para la cola de pendientes](cases/08-partial-index) | Los 100 pedidos pendientes más antiguos | Un índice parcial `WHERE status = 'pending'` |

## Cómo se mide

El ejecutor repite estos pasos por cada caso, sobre una sola conexión:

1. Limpia lo que el caso pudo dejar de una corrida anterior.
2. Prepara lo que ya existiría en un sistema real (`prepare.sql`, si el caso lo tiene).
3. Corre `ANALYZE`, para que el planificador vea estadísticas al día.
4. Calcula los parámetros desde los datos (`params.sql`), así no dependen de la escala.
5. Mide la consulta lenta: 2 corridas de calentamiento y 10 corridas de `EXPLAIN (ANALYZE, BUFFERS, TIMING OFF, FORMAT JSON)`. Se guarda la mediana.
6. Aplica el arreglo y lo cronometra, y anota el tamaño de los índices que creó. Vuelve a correr `ANALYZE`.
7. Mide la consulta rápida igual que la lenta.
8. Compara las filas de las dos versiones, por valores y no por nombres de columna.
9. Revisa que los planes tengan los nodos que el caso espera (por ejemplo, `Seq Scan` en la lenta e `Index Scan` en la rápida).
10. Limpia otra vez, aunque algo haya fallado, y deja la base como estaba. El caso 04 borra la extensión `pg_trgm` al limpiar, aunque existiera antes de correrlo.

La sesión fija tres ajustes: `jit = off`, porque la compilación JIT suma un tiempo que no tiene que ver con el índice; `max_parallel_workers_per_gather = 0`, para que el plan no cambie según los núcleos de la máquina; y `TimeZone = 'UTC'`, para que el mismo día dé las mismas filas en cualquier máquina. Las consultas con fechas dan lo mismo en cualquier zona, porque lenta y rápida interpretan el día en la zona de la sesión; lo que cambia con la zona es qué día de negocio se pide. `TIMING OFF` evita que `EXPLAIN` lea el reloj en cada nodo, que distorsiona las consultas muy cortas.

Lo que esta medición no dice:

- Es caché caliente. Los datos caben en memoria y el calentamiento los deja ahí: en ningún caso hubo que leer un bloque de fuera de la memoria de PostgreSQL. Con caché fría los tiempos serían otros, y es probable que la distancia entre lenta y rápida creciera.
- Es una sola máquina, con Docker sobre WSL2 en Windows. Otra máquina da otros milisegundos.
- Es una sola conexión, sin usuarios en paralelo ni escrituras mientras se lee.
- Son tiempos del servidor (`Execution Time` de `EXPLAIN`), no del cliente: no incluyen la red ni el tiempo de leer las filas en la aplicación.
- El paralelismo está apagado para que el plan no dependa de los núcleos de la máquina. Con los valores por defecto, las lecturas completas de la tabla podrían ir más rápido y las «veces» de la tabla serían menores.
- Los parámetros se envían ligados, y PostgreSQL arma un plan para esos valores concretos. Una aplicación con sentencias preparadas puede terminar usando un plan genérico, distinto del que se ve aquí.

## Lo que salió mal en el camino

Tres tropiezos reales. Las cifras de esta sección (574.65 ms, 447.01 ms, 219 ms y los 50 clientes del `char(2)`) son de corridas anteriores que no están en el repo, así que no se pueden reproducir con `results/`.

**`char(2)` contra un parámetro `text`.** La columna del país era `char(2)`. Al compararla con un parámetro `text`, PostgreSQL convertía la columna en cada fila, y esa conversión le quita al planificador las estadísticas: estimaba 50 clientes cuando había 4039 (a escala `ci`). Con esa estimación elegía un plan pensado para pocas filas. Se cambió la columna a `text` con una regla que exige dos letras mayúsculas.

**El arreglo del caso 06 salió más lento que la consulta original.** La primera versión midió 574.65 ms contra 447.01 ms de la lenta. El planificador eligió un Merge Join que recorría el millón de pedidos por el índice. Con un índice `(customer_id, created_at)` y `count(o.customer_id)` en lugar de `count(o.id)`, la consulta se resuelve solo con el índice. Sin índice alguno, el mismo `JOIN` hacía un Hash Join de 219 ms. Los números de esta versión son de esa primera corrida, no de la tabla de arriba. El caso 06 cuenta el detalle.

**Testcontainers arranca PostgreSQL con `synchronous_commit=off`.** Con ese ajuste, el `VACUUM` posterior al sembrado no marcaba las páginas como visibles, y sin mapa de visibilidad el caso 07 nunca usaba un index-only scan. El contenedor de las pruebas vuelve a encender `synchronous_commit` y una prueba vigila que todas las páginas queden visibles.

## Cómo correrlo

Necesitas Docker con Compose y el SDK de .NET 10.

```bash
cp .env.example .env
```

Abre `.env` y cambia la contraseña en las dos líneas donde aparece (`POSTGRES_PASSWORD` y dentro de `QUERYLAB_CONNECTION`). Después:

```bash
docker compose up -d --wait
export QUERYLAB_CONNECTION="$(grep '^QUERYLAB_CONNECTION=' .env | cut -d= -f2-)"
```

La cadena de conexión lleva `;`, y `source .env` la corta en el primero. Por eso se lee con `grep`.

```bash
dotnet run -c Release --project src/QueryLab.Runner -- seed --scale full
dotnet run -c Release --project src/QueryLab.Runner -- run
dotnet run -c Release --project src/QueryLab.Runner -- docs
dotnet run -c Release --project src/QueryLab.Runner -- docs --check
```

`seed` borra y vuelve a crear el esquema `shop`, así que apúntalo solo a una base de pruebas. `run` mide los ocho casos y escribe `results/`. Con `run --case NN` mides un solo caso, y exige `--out` con una carpeta propia para no pisar el informe completo. `docs` llena las tablas y el gráfico desde `results/latest.json`, y `docs --check` sale con código 1 si algo no coincide. Para probar rápido, `seed --scale ci` carga una escala mucho más pequeña.

Las pruebas necesitan Docker, porque levantan su propio PostgreSQL:

```bash
dotnet test -c Release
```

Sin Docker, el ejecutor sirve con un PostgreSQL 18 propio: apunta `QUERYLAB_CONNECTION` a él, con un usuario que pueda crear esquemas y extensiones (el caso 04 usa `pg_trgm`). Los planes cambian entre versiones, ver el [ADR 0001](docs/adr/0001-postgresql-fijado-en-compose-pruebas-y-ci.md). Al terminar, `docker compose down -v` apaga el contenedor y borra los datos.

## Estructura

```text
cases/            una carpeta por caso: SQL plano, case.json y README
db/               esquema (schema.sql) y generador de datos (seed.sql)
docs/             decisiones (adr/) y el anexo sobre Oracle
results/          la última medición: latest.json, latest.md, chart.svg y plans/
src/QueryLab.Core/    carga de casos, medición, comparación de resultados e informes
src/QueryLab.Runner/  la línea de comandos: seed, run y docs
tests/            pruebas unitarias y de integración (PostgreSQL con Testcontainers)
.github/          CI y dependabot
```

## Decisiones

- [0001](docs/adr/0001-postgresql-fijado-en-compose-pruebas-y-ci.md): PostgreSQL 18.7 fijado igual en compose, pruebas y CI.
- [0002](docs/adr/0002-medir-con-explain-calentamiento-y-mediana.md): medir con `EXPLAIN (ANALYZE, BUFFERS, TIMING OFF)`, calentamiento y mediana de 10.
- [0003](docs/adr/0003-un-caso-es-una-carpeta-de-sql-plano.md): un caso es una carpeta de SQL plano con `case.json`.
- [0004](docs/adr/0004-datos-generados-y-deterministas.md): datos generados y deterministas.
- [0005](docs/adr/0005-cada-caso-prueba-equivalencia-y-plan.md): cada caso prueba que devuelve lo mismo y que el plan es el que dice.
- [0006](docs/adr/0006-cifras-de-la-documentacion-generadas-desde-los-resultados.md): las cifras de la documentación se generan desde los resultados.

## Y en Oracle

Una guía de equivalencias escrita, sin medir, en [`docs/oracle.md`](docs/oracle.md).

## English summary

Slow-query laboratory for PostgreSQL. An invented online shop (customers, products, orders) with one million generated orders and eight screens or reports that get slow on any system. Each case has the slow query, the fix, a measurement of both versions, and a test that the fixed query returns exactly the same rows.

A .NET 10 runner measures each case with `EXPLAIN (ANALYZE, BUFFERS, TIMING OFF)`: two warm-up runs, ten measured runs, median. Session settings are fixed (`jit = off`, no parallel workers, `TimeZone = 'UTC'` so the same day gives the same rows on any machine). The numbers in the docs and the chart are generated from `results/latest.json`, and CI fails if they drift.

Limits: warm cache, one machine (Docker on WSL2 on Windows), one connection, server-side times. Millisecond ratios on sub-millisecond queries vary a lot between runs, so conclusions rest on blocks read and on plan shape. To run it: `cp .env.example .env`, `docker compose up -d --wait`, then `seed --scale full`, `run` and `docs` with the runner (commands above). Tests need Docker. Text is in Spanish. The Oracle notes are written, not measured.

## Licencia y autor

MIT, ver [LICENSE](LICENSE).

Jhon Díaz Botero: [sitio web](https://jhondiazbotero.github.io), [GitHub](https://github.com/jhondiazbotero) y [LinkedIn](https://www.linkedin.com/in/jhon-bayron-diaz-botero-45a5951b8).
