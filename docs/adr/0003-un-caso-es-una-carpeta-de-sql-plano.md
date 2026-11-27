# 0003. Un caso es una carpeta de SQL plano con case.json

Estado: aceptada.

## Contexto

Cada caso se explica por separado, y quien lo lee quiere copiar el SQL tal cual a un cliente de base de datos, sin pasar por código. Además, agregar un caso no debería exigir tocar el ejecutor ni las pruebas.

## Decisión

Un caso es una carpeta `cases/NN-nombre/` con archivos de SQL plano y un `case.json`:

- `case.json`: el título, si el orden de las filas importa (`ordered`) y los nodos de plan esperados en la consulta lenta y en la rápida.
- `params.sql` (opcional): calcula los parámetros desde los datos, para que no dependan de la escala.
- `prepare.sql` (opcional): lo que ya existiría antes del problema, como un índice previo.
- `slow.sql`, `fast.sql` y `fix.sql` (opcional): la consulta lenta, la rápida y el arreglo de esquema.
- `cleanup.sql`: deja la base como estaba.
- `README.md`: la explicación, en español.

Los parámetros se escriben como `@nombre` y el ejecutor los liga con los valores de `params.sql`.

## Consecuencias

- Agregar un caso es agregar una carpeta. Las pruebas de integración recorren todas las carpetas de `cases/`, así que el caso nuevo queda probado sin escribir más código.
- El SQL de los README es el mismo de los archivos: se copia, no se reescribe.
- El SQL queda sin tipos de C# ni plantillas. A cambio, el ejecutor solo sabe leer parámetros con `@nombre` y un `params.sql` que devuelve una sola fila.
- `fix.sql` y `cleanup.sql` pueden traer varias sentencias (el caso 04 crea una extensión y un índice).

## Alternativas descartadas

- SQL escrito dentro de clases de C#: obliga a copiarlo a otro sitio para correrlo a mano.
- Un solo archivo SQL por caso con secciones marcadas: mezcla la consulta lenta, la rápida y el arreglo, y se cuela un error al partirlo.
