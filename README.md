# AORUS 15G · Thermal Control

Aplicación nativa de Windows para **monitorizar y controlar los ventiladores de un AORUS 15G YC** sin depender de ControlCenter. Habla directamente con la interfaz ACPI-WMI del firmware Gigabyte (`GB_WMIACPI_Get` / `GB_WMIACPI_Set`), la misma que usaba la aplicación original.

> Proyecto independiente. No está afiliado, patrocinado ni respaldado por GIGABYTE/AORUS.

![Resumen térmico](docs/img/01-resumen.png)

## Descargas

- [Instalador 1.4.0](https://github.com/mikolatero/aorus15g-thermal-control/releases/download/v1.4.0/Aorus15GThermal-Setup-1.4.0.exe) (recomendado)
- [ZIP portátil 1.4.0](https://github.com/mikolatero/aorus15g-thermal-control/releases/download/v1.4.0/Aorus15GThermal-1.4.0-win-x64.zip)
- [Ejecutable 1.4.0](https://github.com/mikolatero/aorus15g-thermal-control/releases/download/v1.4.0/Aorus15GThermal.exe)
- [Hashes SHA-256](https://github.com/mikolatero/aorus15g-thermal-control/releases/download/v1.4.0/SHA256SUMS-1.4.0.txt) y [manifiesto de actualización](https://github.com/mikolatero/aorus15g-thermal-control/releases/download/v1.4.0/update.json)
- [Última release](https://github.com/mikolatero/aorus15g-thermal-control/releases/latest) · [Código fuente](https://github.com/mikolatero/aorus15g-thermal-control)

Este repositorio contiene solo el código y la documentación propios. **No incluye BIOS, firmware, la aplicación ControlCenter ni DLLs de GIGABYTE.** Los binarios propios se publican como assets de la release, no se versionan en Git.

## Qué incluye

- **Resumen térmico**: temperatura de CPU y GPU, RPM de ambos ventiladores, perfil activo, carga de CPU, frecuencia base, RAM e historial de 6 minutos.
- **Perfiles de firmware**: Normal, Silencioso, Gaming, Turbo, Manual (30–100 % en pasos del 5 %) y Auto limitado (techo de velocidad).
- **Mi curva**: curva editable de temperatura → velocidad (2–8 puntos), con subida inmediata y bajada suavizada tras 4 lecturas (8 s).
- **Calibrar curva**: benchmark de CPU por fases (25 → 50 → 75 → 100 %) que busca en cada una la velocidad mínima de ventilador que mantiene el objetivo (70–85 °C) y construye y aplica una curva nueva. La temperatura de control es la **mayor entre CPU y GPU**; para incluir el calor real de la GPU, ejecuta tu juego o una carga de GPU durante la calibración. La curva anterior se puede restaurar.
- **Guardián térmico**: si CPU o GPU alcanzan el umbral (93 °C por defecto) durante 2 lecturas, fuerza el 100 % hasta que la temperatura baje 8 °C durante 10 lecturas. Si se pierden los sensores, vuelve al perfil Normal.
- **Fn+F1**: máximo temporal de los ventiladores (100 %). La primera pulsación guarda el perfil actual; la segunda lo restaura, o lo hace solo al vencer el temporizador configurado. Funciona con la app abierta, aunque no esté en primer plano, y se cancela al salir de verdad de la app o al elegir otro perfil.
- **Temporizador y bandeja**: programa el máximo 5, 10, 15 o 30 minutos; la bandeja del sistema ofrece menú rápido de perfiles, temporizador y salida. Cerrar la ventana la oculta en la bandeja y la app sigue controlando los ventiladores.
- **HUD compacto**: ventana pequeña siempre encima con CPU, GPU, perfil, salida y RPM de ambos ventiladores. No aparece en la barra de tareas, se arrastra con el ratón, se muestra u oculta desde la bandeja o desde Sistema y tiene menú de perfiles con el botón derecho.
- **Registro térmico continuo**: opción para escribir una fila cada 2 s (temperaturas, RPM, perfil, salida, guardián, alimentación, carga y frecuencias) en un CSV diario, con estadísticas de sesión, exportación y apertura de la carpeta. Sigue registrando con la ventana oculta en la bandeja.
- **Inicio con Windows en bandeja**: opción para crear una tarea programada al iniciar sesión para el usuario actual, con privilegios altos y arranque en bandeja (`--tray`), sin pedir UAC cada vez. Si se abre la app de nuevo, se muestra la instancia que ya está en la bandeja.
- **Modo de energía de Windows enlazado**: opción para aplicar el modo de energía de Windows (Mejor eficiencia / Equilibrado / Mejor rendimiento) según el perfil de ventiladores activo. Al desactivar el enlace o cerrar la app se restaura el modo que estaba activo al iniciarla.
- **Perfiles automáticos**: cambia entre el perfil de corriente y el de batería al enchufar/desenchufar, y aplica una regla de perfil al detectar en primer plano el `.exe` de un juego. Al salir del juego vuelve al perfil base. Un cambio manual durante el juego se respeta.
- **Test de salud térmica**: carga todos los núcleos durante 30 s, 1 min o 3 min, mide pico, media, RPM, frecuencia y enfriamiento, detecta de forma orientativa limitación térmica y exporta un CSV.
- **Arranque y cierre seguros**: siempre arranca aplicando Normal; al salir de verdad de la app restaura Normal por defecto. Cerrar la ventana a la bandeja no cierra la app ni restaura el perfil.
- **Diagnóstico**: modelo/BIOS, estado de WMI, métodos disponibles, lecturas directas de los getters, origen de cada sensor y registro reciente. Permite exportar/copiar el informe.
- **Modo demo** (`--demo`): interfaz y lógica con firmware simulado. No toca el hardware.

![Control de ventiladores](docs/img/02-ventiladores.png)
![Mi curva](docs/img/03-curva.png)
![Máximo temporal con Fn+F1](docs/img/05-fn-f1.png)
![Automatización, bandeja y temporizador](docs/img/06-automatizacion.png)
![Test de salud térmica](docs/img/07-test-termico.png)
![Calibración de curva en curso](docs/img/09-calibracion.png)
![Resultado de la calibración](docs/img/10-calibracion-resultado.png)
![Sistema: HUD, inicio, energía y registro](docs/img/11-sistema.png)
![HUD compacto](docs/img/12-hud.png)

## Instalador

También se publica `Aorus15GThermal-Setup-1.4.0.exe`, compilado con Inno Setup:

1. Ejecútalo y acepta la elevación de administrador.
2. Instala la app en `C:\Program Files\Aorus15GThermal`, con accesos directos en el menú Inicio y, si lo marcas, en el escritorio. Copia el manual, las capturas, las licencias y los avisos.
3. Al terminar puedes marcar **Ejecutar AORUS 15G Thermal Control** para abrirla.
4. Para desinstalar, usa **Configuración → Aplicaciones** o el acceso **Desinstalar** del menú Inicio. El desinstalador elimina también la tarea programada `Aorus15GThermal` si tenías activado el inicio con Windows; los ajustes, logs y CSV de `C:\ProgramData\Aorus15GThermal` se conservan.

Instalar en `Program Files` es además la ubicación recomendada si vas a activar el inicio con Windows en la bandeja: solo los administradores pueden modificar esa carpeta.

## Actualizaciones: base preparada

La app **1.4.0 todavía no se actualiza sola**. Cada release publica `update.json` como fuente de verdad para un futuro actualizador: versión, etiqueta, URL de descarga, tamaño y SHA-256 del instalador y de los portátiles. El contrato está en [updates/update.schema.json](https://github.com/mikolatero/aorus15g-thermal-control/blob/main/updates/update.schema.json), el generador en [tools/New-UpdateManifest.ps1](https://github.com/mikolatero/aorus15g-thermal-control/blob/main/tools/New-UpdateManifest.ps1) y el diseño de integración en [docs/ACTUALIZACIONES.md](docs/ACTUALIZACIONES.md).

URL estable del manifiesto:

```text
https://github.com/mikolatero/aorus15g-thermal-control/releases/latest/download/update.json
```

Al implementar el cliente, deberá descargar el manifiesto, comparar versiones, verificar tamaño y SHA-256 del instalador y pedir confirmación antes de cerrar la app y ejecutar el instalador. El repositorio y las releases ya usan los nombres y la estructura que ese cliente necesitará. Mientras tanto, las actualizaciones se instalan manualmente ejecutando el instalador nuevo sobre la versión anterior.

## Inicio rápido

1. Ejecuta `Aorus15GThermal-Setup-1.4.0.exe` (recomendado) o descomprime `Aorus15GThermal-1.4.0-win-x64.zip` en una carpeta local.
2. Ejecuta `Aorus15GThermal.exe` y acepta la elevación de administrador.
3. Comprueba que la cabecera muestra **WMI conectado** y que aparecen temperaturas/RPM.
4. Prueba primero `Normal`; después `Manual` al 50 % y vuelve a `Normal`. Si los ventiladores no responden, no uses Manual/Turbo y exporta el informe de diagnóstico.
5. Con la app abierta, pulsa **Fn+F1** dos veces: la primera debe forzar el 100 % temporal y la segunda volver al perfil anterior.
6. En **Automatizar** puedes configurar los perfiles de corriente/batería, añadir juegos y elegir la duración de Fn+F1. En **Test térmico** puedes lanzar una carga de 30 s como primera prueba. En **Calibrar curva** puedes lanzar el benchmark de fases; la primera vez, pruébalo con tu juego abierto si quieres que la GPU forme parte de la calibración.
7. En **Sistema** puedes activar el HUD, el registro térmico, el inicio con Windows en la bandeja y el enlace con el modo de energía de Windows.

La guía completa está en [docs/INSTALACION_Y_USO.md](docs/INSTALACION_Y_USO.md).

## Cómo obtiene los datos

| Dato | Fuente principal | Respaldo |
|---|---|---|
| Temperatura CPU | `GB_WMIACPI_Get.getCpuTemp` | LibreHardwareMonitor (local) → zona térmica ACPI |
| Temperatura GPU | `getGpuTemp1` / `getGpuTemp2` | NVIDIA NVAPI en espacio de usuario → LibreHardwareMonitor |
| RPM CPU / GPU | `getRpm1` / `getRpm2` | LibreHardwareMonitor si ambos faltan |
| Control de ventiladores | WMI ACPI `GB_WMIACPI_Set` | Sin respaldo directo al EC (por seguridad) |
| Atajo Fn+F1 | Raw input HID propietario del teclado (`0xFF02/1`, informe `04 00 00 84`) | Ninguno; requiere que la app esté abierta |
| Perfiles automáticos | Proceso en primer plano (`GetForegroundWindow`) y estado de corriente (`GetSystemPowerStatus`) | Se desactivan si no hay datos fiables |
| Frecuencia para el test | `CallNtPowerInformation(ProcessorInformation)` | El test indica “no determinada” si no hay frecuencia |
| Temperatura de control de la curva y calibración | `max(CPU, GPU)` de los sensores anteriores | Si falta uno, se usa el que esté disponible; la GPU ausente se indica en el resultado |
| Carga de CPU de la calibración | Hilos de cálculo con ciclo de trabajo por fase (25/50/75/100 %) | La carga de GPU no la genera la app: procede de tu juego o benchmark |
| Registro térmico continuo | Cada lectura del controlador (2 s), en `logs\thermal-YYYYMMDD.csv` | — |
| Modo de energía de Windows | `PowerSetActiveOverlayScheme` (powrprof) con los GUID de Mejor eficiencia, Equilibrado y Mejor rendimiento | Si la API no está disponible, el enlace queda deshabilitado |
| Inicio con Windows | Tarea programada del Programador de tareas al iniciar sesión, token interactivo y privilegios altos | Si no se puede crear, se muestra el error y no se cambia nada |

LibreHardwareMonitor solo se inicializa si falta alguna temperatura o ambos RPM. En el AORUS 15G YC lo habitual es que la GPU se lea por NVAPI y la CPU/RPM por WMI, sin cargar el respaldo.

## Compilar y probar

Requisitos: Windows 10/11 x64 y [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

```powershell
dotnet run --project tests\Aorus15GThermal.Tests\Aorus15GThermal.Tests.csproj -c Release
dotnet publish src\Aorus15GThermal\Aorus15GThermal.csproj -c Release -r win-x64 `
  --self-contained true -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true
```

O simplemente ejecuta `build.ps1`: corre las pruebas, publica el ejecutable autocontenido, crea el ZIP y compila el instalador en `dist\` si encuentra `ISCC.exe` (en `analysis\innosetup6-extracted\app\` o en el PATH). Cuando existe el instalador, genera además `dist\update.json` y `dist\SHA256SUMS-1.4.0.txt` para publicarlos en la release.

Durante la investigación se instalaron herramientas locales en `analysis\` (no forman parte de la distribución). El código propio está en `src\`, `tests\` y `tools\`.

## Estado de verificación

- **Probado**: lógica de perfiles, curva, histéresis, guardián, pérdida de sensores, cierre, Fn+F1 y su temporizador, perfiles automáticos por energía/juego, test térmico con limitación y CSV, calibración de curva (fases, ajuste de velocidad, uso de la temperatura de GPU, aborto, cancelación, curva final y bloqueos del controlador) y formato del registro térmico — 41 pruebas de lógica; patrón HID de Fn+F1, simulación dependiente de carga/ventilador/GPU, editor de curva, logger térmico real con exportación, consulta de la tarea programada y disponibilidad del modo de energía — 7 pruebas de integración; interfaz completa de ocho pantallas, HUD y registro continuo reales en simulación, flujo de cierre a bandeja, inicio `--tray` y enlace de energía con API real (cambios Normal/Silencioso/Gaming y restauración); degradación controlada cuando no existen clases Gigabyte WMI.
- **Instalador**: compilado con Inno Setup 6.2.2; se probó una variante sin elevación (misma estructura) instalando en una carpeta de usuario, comprobando archivos, versión, accesos directos y desinstalación. La ejecución del instalador final con UAC y la eliminación de la tarea programada real desde el desinstalador quedan pendientes de validar en un equipo con elevación interactiva.
- **Pendiente de probar en el AORUS 15G YC físico**: acceso WMI real (clases/métodos y respuesta de los ventiladores), NVAPI con la RTX del portátil, sensores de respaldo con permisos de administrador, la recepción real del informe HID de Fn+F1, la detección de juegos con juegos reales, la carga/frecuencia del test térmico, la calibración real con CPU y GPU (precisión de los puntos, tiempo de convergencia y temperatura con el juego en marcha), el HUD sobre un juego real, la creación de la tarea de inicio con Windows desde la app elevada y la restauración del modo de energía en el AORUS. La consulta y el modelo COM de la tarea programada sí se probaron sin elevación, y el HUD/registro con `--tray` en el preview.

El detalle y la lista de comprobación están en [docs/VERIFICACION.md](docs/VERIFICACION.md). El análisis del instalador y del firmware está en [docs/ANALISIS_CONTROLCENTER.md](docs/ANALISIS_CONTROLCENTER.md).

## Seguridad

- No escribe en la BIOS, no actualiza el EC y no usa accesos directos a sus registros. Solo invoca métodos ACPI-WMI documentados por la propia aplicación original.
- Limita la velocidad manual al rango 30–100 %. No se puede ordenar un 0 %.
- No ejecutes ControlCenter simultáneamente: ambos podrían competir por el mismo estado del firmware.
- El test térmico es una carga intensiva de CPU. Úsalo solo con el portátil ventilado y detenlo si observas temperaturas anómalas o un comportamiento extraño.
- La calibración de curva también es una carga intensiva de CPU, repartida en fases. El guardián sigue armado y la calibración se detiene si la temperatura alcanza el límite de seguridad; no uses el modo Manual ni cierres la tapa durante el benchmark.
- La app **no genera carga de GPU propia**: usa la temperatura de GPU que lean NVAPI/WMI/LibreHardwareMonitor. Para que el calor de la GPU cuente, ejecuta tu juego o un benchmark de GPU durante la calibración; si la GPU no está cargada, la curva se basa principalmente en la CPU.
- El inicio con Windows crea una tarea programada para el usuario actual con privilegios altos. Si no quieres que siga iniciándose, desactiva la opción en **Sistema** antes de borrar la carpeta de la app; si borras primero el ejecutable, elimina la tarea “Aorus15GThermal” desde el Programador de tareas.
- Para el inicio con Windows, guarda la app en una carpeta que solo puedan modificar los administradores (por ejemplo, `C:\Program Files\Aorus15GThermal`). Si está en una carpeta de usuario, la app pide confirmación antes de crear la tarea, porque cualquier proceso de ese usuario podría sustituir el ejecutable que se lanzará elevado.
- El enlace con el modo de energía de Windows cambia un ajuste del sistema que afecta a todas las aplicaciones. Al desactivarlo o cerrar la app se restaura el modo que estaba activo al iniciarla; si la app se cierra de forma forzada, el sistema puede quedar con el último modo aplicado.
- El registro térmico se guarda solo en el equipo, en la carpeta de registros de la app. No se envía a Internet.
- Cerrar la ventana con “Mantener en bandeja al cerrar” activado no restaura Normal: la app sigue en ejecución. Usa **Salir (restaurar Normal)** en el menú de la bandeja para terminar de verdad. Si el test térmico está activo al cerrar a bandeja, se cancela.
- Si la app se cierra de forma forzada en Manual o Turbo, el firmware puede conservar ese estado. Vuelve a abrir la app (aplica Normal al arrancar) o reinicia el portátil.

Licencia MIT. Los componentes de terceros y sus licencias están en [AVISOS-TERCEROS.txt](AVISOS-TERCEROS.txt).
