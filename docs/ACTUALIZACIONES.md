# Autoactualizador basado en GitHub Releases

## Estado en la versión 1.6.0

La app **1.6.0 incluye el cliente de actualizaciones**. Comprueba la última release estable de este repositorio, descarga el instalador cuando hay una versión nueva y lo instala únicamente con confirmación del usuario, después de cerrar la app de forma ordenada y volver a abrirla.

Lo que se publica sigue siendo un único manifiesto por release, `update.json`, generado por `tools/New-UpdateManifest.ps1` y adjunto a la release. El contrato v1 está en [`updates/update.schema.json`](https://github.com/mikolatero/aorus15g-thermal-control/blob/main/updates/update.schema.json).

La app **no usa la API de GitHub** para consultar versiones ni guarda tokens: solo descarga el manifiesto y el instalador por HTTPS desde las URL fijas del repositorio.

## Fuente de verdad

El manifiesto de la última release estable se publica en una URL fija:

```text
https://github.com/mikolatero/aorus15g-thermal-control/releases/latest/download/update.json
```

`latest` ignora borradores y versiones preliminares. Por tanto, una release debe publicarse como estable, con el manifiesto y todos los activos ya adjuntos, antes de considerarla disponible para actualización.

El repositorio, la URL del manifiesto y los nombres de los activos están fijados en código. El cliente no acepta un origen arbitrario.

## Comportamiento del cliente

### Comprobación

- Se consulta al arrancar, cuando la interfaz y el control térmico ya están listos, y como máximo una vez cada 24 horas. Un temporizador interno revisa cada hora si vuelve a tocar; no consulta GitHub cada hora.
- La tarjeta **Actualizaciones** de **Sistema** permite hacer una comprobación manual con **Buscar actualizaciones**.
- La opción **Automática** de esa tarjeta se guarda en `settings.json` (formato de ajustes v5). Desactivarla impide las comprobaciones automáticas, pero no las manuales.
- La comprobación no bloquea el control térmico ni la interfaz. El lector tiene un tiempo de espera de 20 segundos y un límite de 256 KiB para el manifiesto.
- Se compara la versión instalada, obtenida del ensamblado, con `version` del manifiesto usando mayor, menor y parche como números. Solo se ofrece una versión estrictamente mayor. El canal del contrato es `stable`.
- Un fallo de red, timeout, HTTP 403/429/5xx o un manifiesto inválido no afecta al control de ventiladores. En una comprobación automática se registra en el log y se muestra en la tarjeta sin interrumpir con avisos; en una manual se muestra el error.
- La fecha del último intento queda en `settings.json` para no repetir la comprobación automática en cada arranque.
- La **versión 1.6.0 mostrará “Estás al día”** mientras no exista una release estable posterior a 1.6.0. Las versiones 1.5.0 o anteriores reciben la oferta de la 1.6.0 desde que está publicada como release estable.

### Descarga y verificación

- Solo se descarga el activo `installer` del manifiesto. Los bloques `portableZip` y `portableExe` se validan, pero no se descargan ni se ejecutan.
- Se rechaza cualquier versión de esquema distinta de 1, una app o canal que no sean los esperados, una etiqueta que no coincida con la versión, nombres de archivo distintos de los esperados, URL que no sean exactamente las de descarga del repositorio, tamaños de activo superiores a 256 MiB y hashes que no sean 64 caracteres hexadecimales en minúsculas.
- Las peticiones y sus redirecciones deben ser HTTPS y apuntar a `github.com` o a dominios de `githubusercontent.com`; se rechazan usuarios en la URL, puertos alternativos y más de cinco redirecciones.
- El instalador se escribe primero como `.part` en `%ProgramData%\Aorus15GThermal\Updates\<version>\`. Se cuentan los bytes, se comprueba el tamaño y se calcula el SHA-256 durante la descarga. Solo si todo coincide se mueve al nombre final; si no, se elimina el `.part` y no se ejecuta nada.
- La carpeta `Updates` se restringe a **Administradores y SYSTEM** cuando la app se ejecuta elevada. Los usuarios estándar no deben poder sustituir el instalador entre la verificación y la ejecución.
- Si una comprobación posterior encuentra un instalador ya descargado con el tamaño y el SHA-256 correctos, queda listo para instalar sin volver a descargarlo.
- La app **no instala en cuanto descubre una versión**: hace falta pulsar **Descargar** y después **Instalar y reiniciar**, y aceptar la confirmación. Una descarga o instalación iniciada no se lanza como administrador sin control del usuario.
- En una copia **portátil** (ZIP sin desinstalador) se permite consultar si hay una versión nueva, pero no se descarga ni se instala en caliente. El botón **Ver release** abre la página de la release para actualizar manualmente.
- En **modo demo** no se consulta GitHub ni se instala nada; la tarjeta muestra que está desactivado.

### Instalación y reinicio

1. **Instalar y reiniciar** pide confirmación indicando la versión que se va a instalar. Si hay un **test térmico** o una **calibración** activos, la app pide detenerlos antes; no se instala mientras estén en curso.
2. La app comprueba de nuevo el SHA-256 del instalador y busca el ayudante `Aorus15GThermal.Updater.exe` junto al ejecutable instalado. Lo copia a `%ProgramData%\Aorus15GThermal\Updates\` y verifica su copia.
3. Lanza el ayudante con el instalador, el SHA-256 esperado, la versión, el PID de la app y la ruta de la app. Después llama al cierre normal: se cancela el máximo temporal, se restauran el perfil **Normal** y el modo de energía enlazado, se cierra el CSV y se libera la instancia única.
4. El ayudante espera a que el proceso de la app termine (hasta 90 segundos), comprueba otra vez el SHA-256 del instalador y ejecuta el instalador con `/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP-`. El instalador de Inno Setup conserva el `AppId`, los ajustes, logs y CSV de `ProgramData`, y la tarea programada de inicio con Windows.
5. Si el instalador termina con código 0, el ayudante borra el instalador temporal y abre la app instalada. El instalador actual usa `skipifsilent`, así que no duplica el arranque.
6. Si el instalador falla, el hash no coincide o el usuario cancela el UAC, el ayudante muestra el motivo, conserva el instalador para diagnóstico cuando procede y vuelve a abrir la versión anterior. Si la app no se cerró a tiempo, la actualización se cancela sin ejecutar el instalador.
7. El ayudante registra su actividad en `%ProgramData%\Aorus15GThermal\logs\updater.log`; Inno Setup escribe su propio registro en `install-<version>.log`.
8. El proceso de ayuda solo se usa en copias instaladas. No se sobrescriben los archivos de un ZIP portátil.

El instalador y el ejecutable **no están firmados con Authenticode**. El SHA-256 del manifiesto detecta descargas corruptas o incompletas, pero no autentica frente a un compromiso de la cuenta del repositorio: quien pueda publicar una release puede cambiar a la vez el instalador y su hash. Para una actualización automática con garantías de origen habría que firmar el instalador, verificar esa firma antes de ejecutarlo y, preferiblemente, firmar también el manifiesto. Mientras no exista firma, la instalación siempre requiere confirmación explícita.

## Formato de `update.json`

Ejemplo estructural con hashes de relleno; los valores reales los calcula el generador sobre los artefactos finales:

```json
{
  "schemaVersion": 1,
  "appId": "Aorus15GThermal",
  "version": "1.6.0",
  "tag": "v1.6.0",
  "channel": "stable",
  "publishedAt": "2026-12-31T13:00:00Z",
  "releasePage": "https://github.com/mikolatero/aorus15g-thermal-control/releases/tag/v1.6.0",
  "assets": {
    "installer": {
      "fileName": "Aorus15GThermal-Setup-1.6.0.exe",
      "url": "https://github.com/mikolatero/aorus15g-thermal-control/releases/download/v1.6.0/Aorus15GThermal-Setup-1.6.0.exe",
      "size": 64960810,
      "sha256": "0000000000000000000000000000000000000000000000000000000000000000"
    },
    "portableZip": {
      "fileName": "Aorus15GThermal-1.6.0-win-x64.zip",
      "url": "https://github.com/mikolatero/aorus15g-thermal-control/releases/download/v1.6.0/Aorus15GThermal-1.6.0-win-x64.zip",
      "size": 64678467,
      "sha256": "0000000000000000000000000000000000000000000000000000000000000000"
    },
    "portableExe": {
      "fileName": "Aorus15GThermal.exe",
      "url": "https://github.com/mikolatero/aorus15g-thermal-control/releases/download/v1.6.0/Aorus15GThermal.exe",
      "size": 68357074,
      "sha256": "0000000000000000000000000000000000000000000000000000000000000000"
    }
  }
}
```

Los tamaños son orientativos y los hashes son de relleno; el generador escribe los valores reales. Los campos desconocidos se ignoran, pero una `schemaVersion` no soportada se rechaza. `update.json` no contiene notas de release: **Ver release** abre la página de la release en GitHub.

## Implementación en el repositorio

- `src\Aorus15GThermal.Core\UpdateProtocol.cs`: repositorio, URL fija, límites, versiones, nombres de activos y hosts permitidos.
- `src\Aorus15GThermal.Core\UpdateManifest.cs`: modelos y lector estricto del manifiesto v1.
- `src\Aorus15GThermal.Core\UpdateFeedClient.cs`: descarga del manifiesto, redirecciones controladas y límite de tamaño.
- `src\Aorus15GThermal.Core\UpdateDownloader.cs`: descarga a `.part`, progreso, tamaño, SHA-256 y verificación de archivos ya descargados.
- `src\Aorus15GThermal\UpdateManager.cs`: estado de la operación, detección de copia instalada, carpeta restringida, reutilización del instalador y lanzamiento del ayudante.
- `src\Aorus15GThermal.Updater\Program.cs`: ayudante pequeño compilado con `csc.exe` de .NET Framework 4.x; se incluye dentro del instalador y del ZIP.
- `src\Aorus15GThermal\Views\SystemView.cs`: tarjeta **Actualizaciones**, progreso, botones y opción **Automática**.
- `tests\Aorus15GThermal.Tests`: manifiesto, comparación de versiones, descarga, hash, redirecciones y límites.
- `tests\Aorus15GThermal.AppTests`: detección de copia instalada, comprobación simulada, descarga verificada, reutilización del instalador y rechazo en copia portátil.

`build.ps1` lee la versión del `.csproj`, compila el ayudante, crea el ZIP y el instalador, genera `update.json` y `SHA256SUMS-<version>.txt`. El instalador incluye el ayudante y, al desinstalar la variante real, elimina `%ProgramData%\Aorus15GThermal\Updates`. Si no se encuentra `csc.exe` de .NET Framework 4.x o `ISCC.exe` de Inno Setup 6, el build se detiene o avisa según el caso.

## Procedimiento para una release futura

1. Actualizar la versión en `src\Aorus15GThermal\Aorus15GThermal.csproj`, `app.manifest`, `src\Aorus15GThermal.Updater\Program.cs` (atributos de ensamblado), `installer\Aorus15GThermal.iss` y este documento. `MainForm` y `build.ps1` toman la versión del proyecto.
2. Ejecutar `build.ps1` con el SDK de .NET 8, `csc.exe` de .NET Framework 4.x e `ISCC.exe` de Inno Setup 6. Deben pasar todas las pruebas y la compilación del ayudante.
3. Crear la etiqueta `vX.Y.Z` y una release en modo borrador.
4. Adjuntar a la release: `Aorus15GThermal-Setup-X.Y.Z.exe`, `Aorus15GThermal-X.Y.Z-win-x64.zip`, `Aorus15GThermal.exe`, `update.json` y `SHA256SUMS-X.Y.Z.txt`. El manifiesto se genera para esas versiones exactas.
5. Verificar activos, hashes, digest de GitHub y que `update.json` descargado coincide con el local; después publicar la release como estable, no como borrador ni preliminar.
6. Comprobar que la URL fija de `update.json` devuelve el manifiesto nuevo y que apunta al instalador correcto. Solo entonces está lista para que la consulte una app 1.5.0 o posterior.

El generador puede ejecutarse por separado:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File tools\New-UpdateManifest.ps1 `
  -Version 1.6.0 -DistDirectory dist
```

## Verificación realizada y pendiente

- Probadas la lógica y la integración con HTTP simulado para manifiestos válidos e inválidos, redirecciones permitidas y rechazadas, límite de tamaño, descarga con SHA-256 correcto e incorrecto, archivo `.part` limpio, reutilización del instalador y rechazo en copia portátil.
- El ayudante se probó con un instalador simulado y con el instalador real 1.5.0 en variante sin elevación: esperó al proceso padre, verificó el hash, instaló en la carpeta de prueba, relanzó una app de prueba y el desinstalador dejó la instalación de prueba limpia. El usuario confirmó en su equipo que el actualizador de la 1.5.0 funciona.
- **Pendiente en un equipo con elevación interactiva**: ejecutar el ciclo completo desde la interfaz de una copia instalada en `C:\Program Files`, lanzar el instalador final con UAC real, actualizar desde una release estable superior (1.5.0 → 1.6.0), comprobar la restauración de Normal y energía al cerrar, y verificar el reinicio automático tras la instalación. También queda pendiente la validación final en el AORUS físico.
