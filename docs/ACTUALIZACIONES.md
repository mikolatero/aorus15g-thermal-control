# Autoactualizador basado en GitHub Releases

## Estado en la versión 1.4.0

La app **1.4.0 todavía no incluye un cliente de actualizaciones**: no consulta versiones, no descarga instaladores y no se reinicia sola. Lo que sí queda preparado en el repositorio y en la release es el contrato de datos y el proceso de publicación:

- `updates/update.schema.json` define el formato v1 del manifiesto.
- `tools/New-UpdateManifest.ps1` genera `update.json` a partir de los artefactos reales de `dist\`.
- `build.ps1` lo genera en cada compilación que incluya instalador, junto con `SHA256SUMS-1.4.0.txt`.
- La release `v1.4.0` adjunta `update.json` como activo.

Este documento es la especificación para implementar el cliente más adelante. No es una función disponible en la app actual.

## Fuente de verdad

El manifiesto de la última release estable se publica en una URL fija:

```text
https://github.com/mikolatero/aorus15g-thermal-control/releases/latest/download/update.json
```

`latest` ignora borradores y versiones preliminares. Por tanto, una release debe publicarse como estable, con el manifiesto y todos los activos ya adjuntos, antes de considerarla disponible para actualización.

El manifiesto es la fuente principal. La API de GitHub puede servir para depuración o para mostrar la página de la release, pero no es necesaria para consultar actualizaciones: la API sin autenticación tiene un límite de peticiones por hora y añade una dependencia que el activo estático evita. El cliente no debe usar tokens ni credenciales de GitHub.

## Formato

El JSON Schema está en [`updates/update.schema.json`](https://github.com/mikolatero/aorus15g-thermal-control/blob/main/updates/update.schema.json). Ejemplo estructural de `update.json`; los tamaños son orientativos y los hashes están rellenos con ceros, porque los valores reales los calcula el generador sobre los artefactos finales:

```json
{
  "schemaVersion": 1,
  "appId": "Aorus15GThermal",
  "version": "1.4.0",
  "tag": "v1.4.0",
  "channel": "stable",
  "publishedAt": "2026-12-31T13:30:00Z",
  "releasePage": "https://github.com/mikolatero/aorus15g-thermal-control/releases/tag/v1.4.0",
  "assets": {
    "installer": {
      "fileName": "Aorus15GThermal-Setup-1.4.0.exe",
      "url": "https://github.com/mikolatero/aorus15g-thermal-control/releases/download/v1.4.0/Aorus15GThermal-Setup-1.4.0.exe",
      "size": 63553675,
      "sha256": "0000000000000000000000000000000000000000000000000000000000000000"
    },
    "portableZip": {
      "fileName": "Aorus15GThermal-1.4.0-win-x64.zip",
      "url": "https://github.com/mikolatero/aorus15g-thermal-control/releases/download/v1.4.0/Aorus15GThermal-1.4.0-win-x64.zip",
      "size": 63267862,
      "sha256": "0000000000000000000000000000000000000000000000000000000000000000"
    },
    "portableExe": {
      "fileName": "Aorus15GThermal.exe",
      "url": "https://github.com/mikolatero/aorus15g-thermal-control/releases/download/v1.4.0/Aorus15GThermal.exe",
      "size": 68316012,
      "sha256": "0000000000000000000000000000000000000000000000000000000000000000"
    }
  }
}
```

El cliente solo necesita el bloque `installer` para actualizar; los otros dos describen los activos de descarga manual.

## Invariantes que debe comprobar el cliente

El cliente no debe confiar en que un JSON válido baste. Antes de usarlo debe comprobar:

1. La URL inicial es exactamente la URL fija del repositorio y usa HTTPS. Las redirecciones solo pueden llevar a hosts de descarga de GitHub por HTTPS.
2. `schemaVersion` es `1`; si es mayor, se rechaza el manifiesto hasta que la app sepa interpretarlo.
3. `appId` es `Aorus15GThermal` y `channel` es `stable`.
4. `version` tiene la forma `X.Y.Z` sin prefijos y `tag` es exactamente `v` + `version`. La versión se compara numéricamente (mayor, menor y parche), nunca como texto.
5. `tag` y los nombres de archivo no contienen separadores de ruta ni `..`. Para una versión dada, los nombres esperados son:
   - `Aorus15GThermal-Setup-<version>.exe`
   - `Aorus15GThermal-<version>-win-x64.zip`
   - `Aorus15GThermal.exe`
6. Cada `url` empieza por `https://github.com/mikolatero/aorus15g-thermal-control/releases/download/<tag>/` y termina con exactamente su `fileName`.
7. Cada `size` es un entero positivo razonable y cada `sha256` son 64 caracteres hexadecimales en minúsculas.
8. El manifiesto no supera un límite de tamaño prudente (por ejemplo, 256 KiB) y la respuesta HTTP es 200. Un 304 reutiliza la copia en caché previamente validada.

Conviene ignorar campos futuros desconocidos del JSON, pero rechazar cualquier `schemaVersion` no soportada. El generador actual escribe únicamente los campos del esquema v1 y falla si falta el instalador, el ZIP o el ejecutable.

## Flujo recomendado para el cliente

### Comprobación

- Consultar al arrancar, cuando la UI y el control térmico ya estén listos, y después como máximo una vez cada 24 horas. Añadir una acción manual **Buscar actualizaciones** en **Sistema**.
- No bloquear el hilo de control térmico ni la interfaz durante la petición. Usar un tiempo de espera total corto (por ejemplo, 15–20 s) y tratar 403, 429, 5xx, timeouts y JSON inválido como “no se pudo comprobar”, sin afectar al control de ventiladores.
- Enviar un `User-Agent` identificable, aceptar compresión si se desea y respetar `Cache-Control`/`ETag` cuando existan.
- Obtener la versión instalada del propio ensamblado (no de un texto fijo de la interfaz) y aplicar la actualización solo si la versión del manifiesto es estrictamente mayor que la instalada.
- Ignorar versiones preliminares. Este contrato solo define el canal `stable`; un canal beta requeriría su propia URL y reglas explícitas.
- Registrar internamente el resultado, pero no mostrar un error molesto al usuario si simplemente no hay conexión.

### Descarga y verificación

- Descargar únicamente el bloque `installer`, a una carpeta de trabajo con control de acceso restringido a administradores y SYSTEM. No ejecutar ni extraer los otros activos.
- Usar un nombre de archivo generado a partir de datos validados, nunca una ruta recibida sin sanear. Escribir primero en un archivo `.part` y renombrarlo solo al completar.
- Limitar el tamaño máximo aceptado (por ejemplo, 256 MiB), contar los bytes recibidos y comparar tanto el tamaño como el SHA-256 con el manifiesto antes de ejecutar nada. Si hay discrepancia, borrar el archivo y abortar.
- Comprobar el hash de nuevo justo antes de lanzar el instalador. El archivo descargado y el ejecutable del instalador no deben estar en una carpeta escribible por un usuario estándar.
- No instalar nunca en silencio ni sin consentimiento explícito. La opción predeterminada debe ser instalar al salir o más tarde; el usuario tiene que poder rechazar o posponer la actualización.

### Instalación

1. No ofrecer reiniciar mientras haya un **test térmico** o una **calibración** en curso. Cancelarlos de forma ordenada antes de continuar.
2. Cerrar la app por su ruta normal para que restaure el perfil **Normal** y el modo de energía enlazado, cierre el CSV y libere el mutex de instancia única. No usar una terminación forzada.
3. Lanzar el instalador con UAC. El cliente no debe intentar saltarse el control de cuentas de usuario. Si el usuario cancela, no se cambia nada.
4. Es recomendable separar la instalación en un pequeño proceso ayudante que sobreviva al cierre de la app: lanzar `Aorus15GThermal-Setup-<version>.exe` con `/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP-`, esperar el código de salida y volver a abrir la app desde la ruta instalada. El instalador actual tiene el lanzamiento posterior marcado con `skipifsilent`, así que no duplica el arranque.
5. Si el instalador termina con error, conservar el archivo para diagnóstico, mostrar el código y ofrecer la página de la release para instalarlo manualmente.
6. Tras una instalación correcta, limpiar el archivo temporal y comprobar la nueva versión al arrancar.

El `AppId` de Inno Setup es estable, por lo que una versión nueva instala sobre la anterior. Se conservan los ajustes, logs y CSV de `%ProgramData%\Aorus15GThermal` y la tarea programada del inicio con Windows. El cliente de actualización solo debe actuar sobre una copia instalada por el instalador; no debe sustituir en caliente un ZIP portátil ni archivos de una carpeta elegida por el usuario. Para una copia portátil, ofrecer la descarga de la release y explicar que debe instalar o reemplazar manualmente.

## Seguridad y confianza

- El repositorio y la descarga son públicos y de solo lectura para el cliente. No se guarda ningún token de GitHub en la app.
- La conexión debe usar TLS con validación de certificado; rechazar `http://`, hosts distintos de los de GitHub y rutas construidas con datos sin validar.
- El SHA-256 del manifiesto detecta descargas corruptas o incompletas, pero **no autentica frente a un compromiso de la cuenta del repositorio**: quien pueda publicar una release puede cambiar a la vez el instalador y su hash. Para una actualización automática con garantías de origen hay que firmar el instalador (Authenticode) y verificar la firma antes de ejecutarlo, idealmente junto con un manifiesto firmado. La 1.4.0 no está firmada.
- Mientras no exista firma, el cliente debe seguir pidiendo confirmación y mostrar la versión y la página de la release. No debe habilitarse una instalación completamente desatendida.
- Las releases deben publicarse como estables y completas. No se debe reutilizar una etiqueta ya publicada para cambiar sus binarios: una release inmutable evita que el manifiesto deje de coincidir con los activos.

## Qué faltaría para implementarlo

1. En el núcleo: modelos y lectura del manifiesto, comparación de versiones y validación estricta, con pruebas de manifiestos válidos, incompletos, con hash incorrecto, URL ajena y versión mal formada.
2. En la app: servicio de comprobación en segundo plano, caché diaria y pantalla o sección en **Sistema** con las acciones buscar, descargar, instalar más tarde y ver notas.
3. Un ayudante de actualización o una secuencia equivalente que cierre la app de forma ordenada, verifique el hash de nuevo, ejecute el instalador con UAC y relance la versión instalada.
4. Firmar el instalador y decidir si se firma también el manifiesto antes de habilitar la instalación automática.
5. Probar el recorrido completo con una release de prueba de versión superior en un repositorio de staging o mediante un servidor local de pruebas, y después en el AORUS físico, incluyendo cancelación de UAC, error de hash, pérdida de red y actualización con la tarea de inicio activa.

## Procedimiento para una release futura

1. Actualizar la versión en `src\Aorus15GThermal\Aorus15GThermal.csproj`, `app.manifest`, la etiqueta visible de `MainForm.cs`, `installer\Aorus15GThermal.iss`, este documento, README y el manual.
2. Ejecutar `build.ps1` con el SDK de .NET 8 y, para el instalador, con `ISCC.exe` de Inno Setup 6 disponible. Deben pasar todas las pruebas.
3. Crear la etiqueta `vX.Y.Z` y una release en modo borrador.
4. Adjuntar a la release: `Aorus15GThermal-Setup-X.Y.Z.exe`, `Aorus15GThermal-X.Y.Z-win-x64.zip`, `Aorus15GThermal.exe`, `update.json` y `SHA256SUMS-X.Y.Z.txt`. El manifiesto debe haberse generado para esas versiones exactas de los activos.
5. Verificar la lista de activos, los hashes y el manifiesto descargado; después publicar la release como estable, no como borrador ni preliminar.
6. Comprobar que la URL fija de `update.json` devuelve el manifiesto nuevo y que apunta al instalador correcto. Solo entonces está lista para que la consulte un cliente.

El generador puede ejecutarse por separado:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File tools\New-UpdateManifest.ps1 `
  -Version 1.4.0 -DistDirectory dist
```
