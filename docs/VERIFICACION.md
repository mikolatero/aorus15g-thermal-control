# Verificación: realizado y pendiente

## 1. Entorno de desarrollo

- Windows 11 Pro, versión 10.0.26200 (x64), sesión interactiva.
- Equipo de desarrollo: **ASUS Vivobook Go E1504FA** (AMD Ryzen 5 7520U + Radeon integrada). **No es un AORUS 15G YC** y no expone `GB_WMIACPI_*`.
- SDK local de .NET 8.0.428, compilador `csc.exe` de .NET Framework 4.8.9221, ILSpy 11.3 y UEFIExtract 0.42.0, instalados o disponibles en el equipo para el análisis y la compilación del ayudante.

## 2. Pruebas automáticas de la lógica

Comando:

```powershell
dotnet run --project tests\Aorus15GThermal.Tests\Aorus15GThermal.Tests.csproj -c Release
```

Resultado de la versión 1.6.0: **47 correctas, 0 fallidas** (41 de la base térmica, Fn+F1, automatización, test, calibración, registro y energía; 5 de actualizaciones; y 1 de los controles rápidos de brillo y volumen).

| Prueba | Qué verifica | Resultado |
|---|---|---|
| Duty 30–100 % | Mapeo a 68–229 y redondeo | OK |
| Planes Normal/Silencioso/Gaming | Orden, valores y opcionalidad de `SetNvThermalTarget` | OK |
| Planes Manual/Auto limitado/Turbo | Orden, byte de velocidad y `SetGPUFanDuty` opcional | OK |
| Interpolación y saneado | Curva ordenada, 2–8 puntos, límites y monotonicidad | OK |
| Arranque y métodos opcionales | Normal al iniciar aunque falten métodos opcionales | OK |
| Aplicar y recuperar | Manual/Auto limitado; fallo esencial restaura Normal | OK |
| Guardián | 2 muestras para entrar, 10 para salir, histéresis de 8 °C | OK |
| Curva: subida/bajada | Subida inmediata; bajada solo tras 4 lecturas; sin escrituras de más | OK |
| Curva sin sensores | Pausa a Normal tras 3 lecturas y reanudación al volver | OK |
| Guardián sin sensores | Normal tras 15 lecturas sin temperatura | OK |
| Turbo y guardián | Turbo no entra en guardián ni escribe de más | OK |
| Cierre | Restaura Normal; respeta la opción desactivada | OK |
| Curva sin temperatura | Se rechaza activarla sin una lectura fiable | OK |
| Fn+F1 sobre Mi curva | 100 % temporal, pausa curva/guardián y restaura la curva con la temperatura actual | OK |
| Fn+F1 sobre Manual | Restaura el porcentaje manual guardado (65 % → 148/229) | OK |
| Fn+F1 en Turbo o con guardián | No duplica órdenes ni cambia el estado | OK |
| Fn+F1 sin sensores | Si el perfil previo era curva, restaura Normal | OK |
| Fn+F1 al cerrar | Restaura Normal aunque la opción general esté desactivada | OK |
| Fn+F1 y cambio de perfil | Elegir un perfil en la UI cancela el máximo temporal | OK |
| Automático: energía | Aplica el perfil de batería al desenchufar y el de corriente al enchufar | OK |
| Automático: juego | Aplica la regla del `.exe` en primer plano; al salir vuelve al perfil base | OK |
| Automático: cambio manual | Un cambio de perfil del usuario durante el juego no se revierte al salir | OK |
| Automático: energía durante juego | El cambio de alimentación no pisa el perfil del juego; el base nuevo se aplica al salir | OK |
| Automático: desactivado | Con la automatización apagada no se cambia ningún perfil | OK |
| Fn+F1 con temporizador | La duración configurada fija la expiración, restaura y avisa | OK |
| Test térmico: básico | Fases de carga y enfriamiento, pico, media, RPM, frecuencia y veredicto | OK |
| Test térmico: limitación | Detecta caída sostenida de frecuencia con CPU ≥ 90 °C | OK |
| Test térmico: sin frecuencia | No inventa limitación; el veredicto queda como no determinado | OK |
| Test térmico: CSV | Cabecera de metadatos, separador `;`, muestras y valores escapados | OK |
| Test térmico: bloqueo | Mientras dura, el controlador rechaza cambios de perfil | OK |
| Calibración: fases, ajuste y curva | Cuatro fases de carga, descenso en la fase fría, subida con la carga, objetivo cumplido y curva monótona de 2–8 puntos | OK |
| Calibración: GPU | Con CPU fría y GPU caliente, la GPU obliga a subir el ventilador, se registra su pico y domina las muestras | OK |
| Calibración: aborto por temperatura | Al superar el límite de seguridad falla, no marca objetivo y no propone curva | OK |
| Calibración: cancelar y sin lectura | Cancelar no construye curva; dos muestras sin temperatura hacen fallar el benchmark | OK |
| Calibración: constructor de curva | Ancla a 40 °C/30 %, duplicados fusionados, monotonicidad, rampa al 100 % y fases incumplidas ignoradas | OK |
| Calibración: bloqueos del controlador | Bloquea perfiles, Fn+F1, test térmico y cambio de guardián; pausa la automatización; cancelar restaura el perfil y deja la curva intacta | OK |
| Calibración: validación | Rechaza objetivos fuera de 70–85 °C o a menos de 3 °C del umbral del guardián | OK |
| Calibración: éxito | Al completar aplica Mi curva, guarda la curva nueva, recuerda la anterior y vuelve a permitir Fn+F1 | OK |
| Calibración: alta temperatura en el controlador | Un pico térmico detiene el benchmark, restaura Normal y no sobrescribe la curva | OK |
| Registro térmico: CSV | Cabecera de 17 columnas, perfil/salida/estados, fecha, alimentación y fuente escapada cuando contiene `;` | OK |
| Energía de Windows: mapeo | Silencioso → Mejor eficiencia; Gaming/Turbo → Mejor rendimiento; Normal/Manual/Auto limitado/Mi curva → Equilibrado | OK |
| Actualizador: manifiesto y versiones | Manifiesto v1 válido; 2.0.0 > 1.9.9, 1.10.0 > 1.9.9 y 1.5.10 > 1.5.9; 1.5.0.0 equivale a 1.5.0; hosts permitidos y rechazados | OK |
| Actualizador: manifiesto inválido | Rechaza esquema, app, canal, versión, etiqueta, fecha, página, activo ausente, hash, nombre, URL, esquema HTTP, tamaño cero o excesivo y JSON truncado | OK |
| Actualizador: descarga válida | Descarga 300 000 bytes a `.part`, verifica SHA-256, informa progreso, mueve al destino y detecta un archivo alterado | OK |
| Actualizador: descarga inválida | Hash incorrecto, `Content-Length` incorrecto y cuerpo mayor de lo declarado: falla y no deja archivo final ni `.part` | OK |
| Actualizador: lector del manifiesto | Sigue una redirección de GitHub a su CDN, envía User-Agent y Accept, rechaza hosts ajenos sin contactarlos y limita el tamaño | OK |
| Controles rápidos | Pasos de brillo (10 %) y volumen (5 %), límites 0–100 %, redondeo de escalar a porcentaje, `NaN` seguro y conversión de porcentaje a escalar | OK |

### Pruebas de integración de la app

`tests\Aorus15GThermal.AppTests`: **13 correctas, 0 fallidas**.

| Prueba | Qué verifica | Resultado |
|---|---|---|
| Patrón HID de Fn+F1 | Acepta solo `RIM_TYPEHID`, tamaño 4, count ≥ 1 y bytes `04 00 00 84`; rechaza variantes | OK |
| Simulación de perfiles | Manual 60, Auto limitado 70, Turbo 100 y perfiles automáticos | OK |
| Editor de curva | Movimiento con límites, mínimo de 2 puntos, presets y eventos | OK |
| Simulación térmica | El ventilador enfría la CPU simulada; la carga de CPU y una GPU simulada suben la temperatura y la GPU puede dominar la máxima | OK |
| Registro térmico real | Archivo diario, cabecera, dos filas, estadísticas de CPU/GPU/RPM, exportación con el archivo abierto y cierre | OK |
| Inicio con Windows: consulta | El servicio del Programador de tareas responde y devuelve un estado con detalle sin crear ninguna tarea | OK |
| Energía de Windows: API | `PowerGetEffectiveOverlayScheme` está disponible y devuelve un modo reconocido en este Windows | OK |
| Actualizador: copia instalada y portátil | Una carpeta con `unins000.exe` es instalación administrada; sin desinstalador es copia portátil; una carpeta inexistente no cuenta | OK |
| Actualizador: flujo simulado | Consulta v2.0.0 desde v1.5.0 con HTTP simulado, descarga, verifica SHA-256, queda `ReadyToInstall`, reutiliza el archivo en otra comprobación y marca `UpToDate` con la misma versión | OK |
| Actualizador: copia portátil | Detecta la versión nueva pero no permite descargar ni instalar en caliente y no escribe ningún instalador | OK |
| Fn: clasificación HID | Distingue Fn+F1 (`04 00 00 84`), brillo abajo (`04 00 00 7D`) y brillo arriba (`04 00 00 7E`); rechaza tamaños y bytes ajenos y no confunde los informes de volumen con Fn+F1 | OK |
| UI: repintado de controles | Con handles reales, `GaugeCard` y `MetricCard` invalidan al cambiar el valor y no repintan de más con el mismo valor; el slider confirma (`ValueCommitted`) solo al terminar una interacción del usuario | OK |
| OSD sin foco | Mostrar el OSD de brillo y el de volumen no cambia la ventana en primer plano; tipo, valor y estado de silencio son correctos | OK |

## 3. Verificación de interfaz

Se construyó un arnés (`tools\UiTour`) que abre la aplicación real con firmware y sensores simulados. En la 1.6.0 la simulación comparte estado entre firmware y sensores; la temperatura depende de la carga de CPU, del ventilador y de una carga GPU simulada opcional. El arnés activa además el HUD y el registro térmico reales sobre la simulación, y el controlador recibe el mismo sondeo de 1 s que la app real.

### Recorrido automático

1. Arranque y captura de Resumen.
2. Se activan el **HUD compacto** y el **registro térmico continuo**; se captura el HUD y se comprueba que está visible.
3. Fn+F1 (máximo temporal) y segunda pulsación para restaurar.
4. Manual 60 % y Mi curva.
5. Se abre **Calibrar curva** y se captura la pantalla en reposo (con métricas en vivo).
6. **Preflight de seguridad**: se inicia una calibración, a los 3 s se pulsa el equivalente al botón **Normal** de la cabecera. El registro confirma “Calibración cancelada; perfil Mi curva restaurado.”, “Perfil Normal aplicado.” y “UiTour: Normal detuvo la calibración y restauró el perfil.”.
7. Calibración completa con objetivo 80 °C, fases de 30 s y una carga GPU simulada del 70 % (como si hubiera un juego en marcha). Se capturan el estado en curso y el resultado.
8. Se añaden dos reglas de juego en los ajustes demo, se captura Automatizar.
9. Test térmico de 30 s: se inicia, se captura durante la carga, se detiene y se captura el resultado cancelado.
10. Diagnóstico con las líneas nuevas de calibración y sistema.
11. Se abre **Sistema**, se captura y se leen las estadísticas del registro térmico.
12. Se abre **Brillo y sonido** y se capturan la página y los dos OSD de prueba (brillo y volumen) en modo demo.
13. Capturas a tamaño compacto (1180 × 740) de Resumen, Mi curva y Calibrar curva.
14. Cierre de la ventana: se oculta en la bandeja; el HUD permanece visible; salida real con Normal restaurado.

Resultado de la ejecución final (`tour_exit=0`):

- Las **nueve pantallas** se dibujan completas sin solapamientos a 1340 × 860; Calibrar curva también se comprobó a 1180 × 740. La barra lateral muestra los nueve apartados. En altura compacta (1180 × 740) la barra reduce el paso de sus botones para que el último, **Brillo y sonido**, no pise la tarjeta **Seguro por diseño**; el recorrido final se repitió tras ese ajuste y la captura principal quedó limpia.
- El HUD muestra CPU, GPU, perfil, salida y RPM y permanece visible al cerrar la ventana a la bandeja. La captura `docs/img/12-hud.png` se tomó con el HUD real del arnés.
- El registro térmico escribió unas 300 muestras durante el recorrido: las estadísticas leídas en Sistema marcaban **300 muestras**. Se comprobó que el `settings.json` demo quedó en **versión 5**, con `ShowHud=true`, `ThermalLoggingEnabled=true`, `PowerModeLinkEnabled=false` y `AutoUpdateCheckEnabled=true`. El campo `LastUpdateCheckUtc` conserva la fecha de una comprobación real realizada en la variante de servicios; el modo demo no consulta GitHub.
- El arranque aplica Normal; Fn+F1, Manual 60 %, la calibración y el test térmico funcionan como en versiones anteriores.
- La calibración simulada con GPU cargada terminó en unos 2 min 3 s con **6 puntos de curva**, **CPU máxima 87,1 °C** y **GPU máxima 71,9 °C**. La curva resultante guardada (`40→30, 72→30, 76→30, 81→40, 82→85, 87→100`) pasa a Mi curva. En la tarjeta Sistema se ve la tarjeta **Actualizaciones** en modo demo, con el botón de búsqueda deshabilitado y el aviso de que no se consultan actualizaciones en simulación.
- El preflight confirma que **Normal** detiene una calibración activa y aplica Normal.
- El test térmico se inicia, se cancela y deja resultado; Automatizar muestra las reglas y el Diagnóstico incluye la calibración y el estado del sistema.
- El cierre de ventana registra “UiTour: cierre de ventana ocultado en bandeja correctamente.”, “UiTour: el HUD permanece visible con la ventana en bandeja.” y la salida real registra “Cierre: perfil Normal restaurado en el firmware.” y “Aplicación cerrada.”.
- No quedan procesos `UiTour` tras el recorrido.

### Pruebas específicas de la 1.5.0

- **HUD**: visible con la ventana principal y también en bandeja; la captura se hizo con `PrintWindow` sobre la ventana del HUD. El botón de ocultar y el menú contextual se ejercitaron a través de los métodos del anfitrión, no con clic físico. La posición no se persiste entre reinicios.
- **Registro térmico**: archivo `thermal-20261231.csv` en `%ProgramData%\Aorus15GThermal-Demo\logs`, con cabecera y 17 columnas; la última fila observada fue `2026-12-31 13:05:52;69,4;50,4;69,4;2874;2732;Mi curva;30;No;No;No;No;Corriente;18,3;2801;2801;Simulación local`. Las pruebas de integración cubren además archivo diario, filas, estadísticas y exportación con el archivo abierto.
- **Arranque en bandeja**: con el preview single-file `--demo --tray` solo quedó visible la ventana del HUD (`AORUS 15G · HUD`); la ventana principal no apareció y el log registró “Inicio en la bandeja (--tray).” y “Inicio de AORUS 15G Thermal Control (SIMULACIÓN) en la bandeja.”.
- **Instancia única**: con el preview en modo real y `--tray`, una segunda ejecución salió con código 0 y la primera mostró la ventana principal (`AORUS 15G · Thermal Control`), comprobado enumerando ventanas visibles del proceso.
- **Enlace de energía**: el modo `--services` del arnés usa firmware simulado pero los servicios reales de Windows. Activó el enlace y verificó: original **Mejor rendimiento**; perfil Normal → **Equilibrado**; Silencioso → **Mejor eficiencia**; Gaming → **Mejor rendimiento**; vuelta a Normal → **Equilibrado**; al desactivar, restauración a **Mejor rendimiento**. La prueba se hizo en este Windows y el modo original quedó restaurado. 
- **Inicio con Windows**: la consulta al Programador de tareas se ejecutó sin elevación y devolvió un estado válido; se validó el modelo COM creando y eliminando una tarea temporal equivalente con permisos limitados (mismas propiedades de trigger, acción, logonType y settings). La creación real de la tarea con `RunLevel` alto desde la app elevada no se pudo ejecutar en este entorno sin UAC interactivo; queda pendiente de validación en la app real.
- **Actualizador**: la tarjeta de Sistema se revisó en el recorrido de UI en modo demo y las capturas se regeneraron para la 1.5.0. El flujo de comprobación/descarga se cubrió con HTTP simulado en las pruebas de integración. El ayudante se probó por separado con un instalador simulado y con el instalador real 1.5.0 en variante sin elevación (ver sección 5.2). La prueba interactiva completa desde una copia en `Program Files`, con UAC real y una release estable superior, queda pendiente.

### Pruebas específicas de la 1.6.0

- **Refresco del dashboard**: la causa era que `GaugeCard` y `MetricCard` guardaban el valor en propiedades automáticas sin llamar a `Invalidate()`, de modo que el número nuevo no se repintaba hasta que otro evento forzaba la pintura. Ahora usan campos de respaldo e invalidan al cambiar valor, título, subtítulo o color. La prueba de integración con handles reales confirma el evento `Invalidated` en ambos controles y que asignar el mismo valor no repinta de más; una sonda visual (`analysis\uiprobe`) lo corroboró. El sondeo se bajó a 1 s y el historial de la gráfica se amplió a 400 puntos para conservar los 6 minutos; el subtítulo de la gráfica muestra `Última lectura HH:mm:ss`. `SparkChart` conserva hasta 400 puntos.
- **Brillo por WMI**: sonda real en el equipo de desarrollo (panel identificado como `CMN15F5`): original **60 %**, cambio a 55 → correcto, restauración a 60 → correcta. La lectura WMI inmediata puede devolver durante unos milisegundos el valor anterior; la app usa el valor aplicado para pulsaciones seguidas y solo vuelve a leer WMI pasado un margen de 800 ms, evitando que dos pulsaciones rápidas se pisen. La lectura final de WMI fue 60.
- **Respaldo por plan de energía**: forzando el modo de respaldo en la sonda, original **60 %** con origen “plan de energía de Windows”, cambio a 55 → correcto, restauración a 60 → correcta y lectura final 60; WMI también quedó en 60. Es la vía que usa el brillo del plan de energía de Windows.
- **Volumen por Core Audio**: original **100 % sin silencio**; cambio a 95 → correcto y con callback recibido; silencio activado y desactivado con callback; restauración a 100 % sin silencio. Se recibieron **4 eventos** de `IAudioEndpointVolumeCallback`. Un aviso inicial “Core Audio devolvió 0x00000001” al restaurar correspondía a `S_FALSE` (operación correcta sin cambio); se corrigió para aceptar cualquier `HRESULT` no negativo y el recorrido posterior con servicios reales ya no mostró avisos.
- **Página y OSD con servicios reales**: `UiTour --quick --services --quick-live` mostró la página con brillo 60 % y volumen 100 %, cambió el brillo al 50 % y el volumen al 95 % con el OSD visible, y restauró **60 % / 100 % sin silencio**. El estado final de WMI fue 60. Las capturas de trabajo están en `analysis\screenshots\v16-live\`.
- **OSD**: la prueba de integración y el recorrido en vivo confirman que el OSD de brillo y el de volumen se muestran con el valor y el estado correctos y que no cambian la ventana en primer plano. La animación/posición se capturó con `PrintWindow` sobre la ventana del OSD.
- **Teclas Fn**: la clasificación de informes HID (`04 00 00 84`, `04 00 00 7D`, `04 00 00 7E`) se cubre con pruebas de lógica/integración; la recepción desde el teclado físico del AORUS queda pendiente (sección 6).
- **Documentación e imágenes**: las capturas se regeneraron para la 1.6.0 (15 imágenes, incluidas la página Brillo y sonido y los dos OSD) y el manual se actualizó a 9 pantallas, `Ctrl+1`…`Ctrl+9` y sondeo de 1 s.

Las capturas finales están en `docs/img/`:

| Archivo | Pantalla |
|---|---|
| `01-resumen.png` | Resumen térmico |
| `02-ventiladores.png` | Control de ventiladores |
| `03-curva.png` | Mi curva |
| `04-diagnostico.png` | Diagnóstico |
| `05-fn-f1.png` | Máximo temporal de Fn+F1 |
| `06-automatizacion.png` | Automatizar |
| `07-test-termico.png` | Test térmico en carga |
| `08-test-resultado.png` | Test térmico cancelado |
| `09-calibracion.png` | Calibrar curva en curso (GPU al 70 % simulado) |
| `10-calibracion-resultado.png` | Resultado de la calibración |
| `11-sistema.png` | Sistema: HUD, inicio con Windows, energía, registro y actualizaciones |
| `12-hud.png` | HUD compacto |
| `13-brillo-sonido.png` | Brillo y sonido |
| `14-osd-brillo.png` | Indicador OSD de brillo |
| `15-osd-volumen.png` | Indicador OSD de volumen |

Limitaciones de esta verificación de interfaz:

- La calibración, el HUD y el registro se probaron con **temperaturas simuladas**; no sustituyen la validación en el AORUS con un juego real.
- El clic real en el **menú contextual de la bandeja**, en el globo de avisos y en el menú/controles del HUD no se probó con un escritorio interactivo; sí se verificaron el icono, la ocultación, la salida real, la captura del HUD y la existencia de los elementos del menú.
- Los botones de las vistas (Iniciar, Detener, Restaurar curva anterior, exportar, abrir carpeta, toggles) se ejercitaron indirectamente a través de los métodos públicos del anfitrión; no se automatizó un clic físico sobre cada control. El botón Normal se comprobó a través de `ApplyFanModeAsync(Normal)`, que es el mismo método que usa su clic.
- El guardián no se puede cambiar durante la calibración según las pruebas de lógica; no se probó a mano en la interfaz.
- El inicio con Windows en modo bandeja se probó con el preview (`--tray`) y la lógica de la tarea con una tarea COM equivalente; la creación de la tarea real con privilegios altos desde la app elevada queda pendiente.
- El enlace de energía modificó el modo real de este Windows durante la prueba y lo restauró; no se probó en el AORUS ni con un cierre forzado de la app.

## 4. Verificación de ausencia de WMI Gigabyte

Se ejecutó `tools\SensorProbe` en el ASUS de desarrollo:

```text
WMI disponible: False
Estado WMI: WMI sin conectar
Diagnóstico: conectado=False, Set=False, Get=False
Lecturas firmware: CPU=, GPU=, Fan1=, Fan2=
SensorFeed: GPU=56, fuente=LibreHardwareMonitor
LibreHardwareMonitor: activo como respaldo
ACPI térmico: no disponible: Acceso denegado
```

Conclusiones:

- La ausencia de las clases Gigabyte se maneja sin excepción no controlada.
- El respaldo LibreHardwareMonitor se inicializa en un ejecutable normal y aporta al menos la temperatura de GPU de la máquina de desarrollo.
- La CPU no pudo leerse por LHM porque el proceso de prueba no era administrador; la app real sí se ejecuta elevada.
- La caída a ACPI térmico también falló por falta de elevación, como era esperable.

Se ejecutó `Diagnostico-WMI.ps1` en el mismo equipo. El script terminó correctamente, detectó la ausencia de ambas clases y generó el informe sin llamar a ningún método `Set`.

También se lanzó el preview single-file en modo real (sin clases Gigabyte). La cabecera mostró **WMI no disponible**, el perfil se mostró como **Sin control**, los controles de ventilador quedaron deshabilitados y la app siguió funcionando con el respaldo de sensores, sin excepciones no controladas. Esta comprobación corresponde a la capa de acceso WMI, que no cambió en la 1.6.0; la calibración no se probó contra hardware Gigabyte real.

## 5. Verificación del instalador de ControlCenter y la BIOS

- El NSIS de ControlCenter se extrajo al 100 % con 7-Zip.
- `DeepFan.dll`, `SmartDashboard.dll`, `MainSkin.dll`, `ControlCenter.exe`, `ComHeader.dll`, `CPUOC.dll`, `drup_info.dll` y `CoreX12.dll` se descompilaron con ILSpy.
- Se localizaron y leyeron las secuencias de ventilador, el mapeo de duty, la tabla de curva de 15 puntos y los getters.
- La BIOS `X5LQVCFB07.rom` se extrajo y se comprobó como AMI Aptio V, versión FB07, EC F001.
- No se encontraron cadenas WMI/ACPI en texto plano en el volcado UEFI extraído; no se modificó ni se flasheó nada.

## 5.1 Instalador propio de la aplicación (Inno Setup)

- Compilado con **Inno Setup 6.2.2** (`ISCC.exe`), extraído localmente en `analysis\`; no se instaló nada globalmente. El script está en `installer\Aorus15GThermal.iss`.
- El instalador final se llama `Aorus15GThermal-Setup-1.6.0.exe`, pide administrador y usa como destino `{autopf}\Aorus15GThermal` (Program Files en Windows x64). Instala la app, el ayudante `Aorus15GThermal.Updater.exe`, `LEEME.txt`, `README.md`, `LICENSE.txt`, avisos, `Diagnostico-WMI.ps1`, documentación con las 15 capturas y licencias de terceros.
- Crea accesos directos en el menú Inicio para la app, el LEEME, la carpeta de documentación y el desinstalador; ofrece como tarea opcional el acceso directo de escritorio y la ejecución al terminar.
- El desinstalador elimina los archivos, accesos directos y, solo en la variante real, ejecuta `schtasks.exe /Delete /TN Aorus15GThermal /F` para retirar la tarea de inicio con Windows y borra `%ProgramData%\Aorus15GThermal\Updates`. Los ajustes, logs y CSV de `ProgramData` se conservan.
- **Prueba sin elevación**: se compiló la misma estructura con `/DTestBuild=1` (AppId y carpeta de prueba, `PrivilegesRequired=lowest`, instalación en `%LOCALAPPDATA%\Programs\Aorus15GThermal-Test`). El instalador silencioso terminó con código 0; se comprobaron los archivos instalados, los 19 archivos de documentación (4 documentos y 15 capturas), el ayudante de actualización, la versión del EXE instalado (`1.6.0.0`), los cuatro accesos directos del menú Inicio y la clave de desinstalación en HKCU. El instalador de prueba se ejecutó además desde el ayudante de actualización real (sección 5.2). El desinstalador silencioso terminó con código 0 y eliminó la carpeta, el grupo del menú Inicio y la clave de desinstalación. Esta variante de prueba omite a propósito el borrado de la tarea programada y de `Updates`.
- **Pendiente**: ejecutar el instalador final interactivo con UAC real, comprobar la instalación en `C:\Program Files`, el acceso directo opcional del escritorio, la ejecución elevada al terminar y el borrado de la tarea programada por el desinstalador. El entorno de desarrollo de esta sesión no tiene elevación interactiva disponible.

## 5.2 Autoactualizador 1.6.0 (cliente y ayudante)

- `updates\update.schema.json` define el formato v1 del manifiesto; `tools\New-UpdateManifest.ps1` lo genera con los tres activos y sus tamaños y SHA-256 reales. `build.ps1` toma la versión del `.csproj`, compila el ayudante con `csc.exe` de .NET Framework 4.8, crea `SHA256SUMS-1.6.0.txt` y genera `dist\update.json`. El esquema v1 y el manifiesto final se validaron con JSON Schema 2020-12; los tamaños y hashes del manifiesto coinciden con los archivos finales.
- **Núcleo**: `UpdateProtocol`, `UpdateManifestParser`, `UpdateFeedClient` y `UpdateDownloader` implementan la URL fija del repositorio, el lector estricto, el límite de tamaño, la lista de hosts HTTPS permitidos, las redirecciones controladas, la descarga a `.part`, el progreso y la verificación por tamaño y SHA-256. Se probaron con HTTP simulado y con el archivo de manifiesto público.
- **App**: `UpdateManager` mantiene el estado, comprueba la versión de ensamblado contra la del manifiesto, detecta si es copia instalada por la presencia de `unins000.exe`, restringe `%ProgramData%\Aorus15GThermal\Updates` a Administradores/SYSTEM, reutiliza un instalador ya verificado y lanza el ayudante. La tarjeta de **Sistema** permite buscar, descargar, ver la release y activar o desactivar la comprobación automática; el estado y la fecha del último intento se guardan en `settings.json` v5.
- **Ayudante**: `Aorus15GThermal.Updater.exe` (13 KB, .NET Framework 4.x, incluido en ZIP e instalador) espera a que termine el proceso padre, comprueba de nuevo el SHA-256, valida que el instalador esté en `ProgramData\Aorus15GThermal\Updates`, ejecuta `/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP-`, relanza la app y limpia el instalador temporal. Si falla, muestra el motivo e intenta relanzar la versión anterior.
- **Pruebas automáticas**: 5 de lógica para el actualizador (manifiesto, versiones, descargas válidas e inválidas, redirecciones y límites) y 3 de integración de la app (detección instalada/portátil, consulta y descarga simuladas con reutilización, y rechazo en copia portátil). Resultado global: **47 de lógica y 13 de integración**, todas correctas.
- **Ayudante, prueba simulada**: se compiló un instalador y una app ficticios; el ayudante verificó el hash, esperó el cierre del proceso padre (1,8 s), ejecutó el instalador después del cierre, lanzó la app de prueba, registró el resultado en `updater.log` y borró el instalador temporal.
- **Ayudante con instalador real**: se ejecutó con el instalador **1.6.0** en variante de prueba sin elevación (`/DTestBuild=1`). El ayudante esperó al proceso padre (empezó a esperar a las 18:42:02 y el padre terminó a las 18:42:04), verificó el SHA-256, ejecutó el instalador con código 0 y relanzó una app ficticia que escribió su marcador. Instaló la **1.6.0.0** con el ayudante, `README.md` y **19 archivos de documentación** (4 documentos y 15 capturas), creó los cuatro accesos directos del menú Inicio y la clave de desinstalación en HKCU, y borró el instalador temporal de `Updates`. El desinstalador silencioso terminó con código 0 y eliminó la carpeta, el menú Inicio y la clave de HKCU; solo quedó el `FakeApp.exe` inyectado por la prueba, que se retiró a mano. El instalador conserva los ajustes de `ProgramData`. En la primera invocación manual de la prueba, PowerShell partió la ruta de la app por el espacio de «Chema Alcaraz» al pasar los argumentos; la app real los entrega con `ArgumentList` (cada argumento entrecomillado), y la repetición con las rutas entrecomilladas completó el ciclo sin errores.
- **Actualizador en el equipo del usuario**: el usuario confirmó que el actualizador de la 1.5.0 funciona.
- **Pendiente**: en un equipo con elevación interactiva, instalar la 1.5.0 en `C:\Program Files` y completar desde la interfaz de esa versión el ciclo Buscar → Descargar → Instalar y reiniciar hacia la 1.6.0 publicada, incluyendo UAC real, cancelación de UAC, error de hash, pérdida de red, restauración de Normal y energía, reinicio automático y actualización con la tarea de inicio activa.

## 6. Pendiente de prueba en el AORUS 15G YC físico

Estas comprobaciones no se pudieron hacer en el equipo de desarrollo:

1. Que `GB_WMIACPI_Set` y `GB_WMIACPI_Get` estén presentes en el arranque real con la BIOS personalizada.
2. Que las secuencias Normal, Manual y Turbo cambien realmente la velocidad de los ventiladores.
3. Que `getCpuTemp` y `getRpm1/2` devuelvan valores válidos y en las unidades esperadas.
4. Que NVAPI detecte la RTX del portátil y devuelva su temperatura.
5. Que LibreHardwareMonitor como respaldo pueda leer la CPU con permisos elevados (si llegara a necesitarse).
6. El comportamiento del guardián con cargas reales y el tiempo de respuesta de los ventiladores.
7. Que el teclado físico envíe el informe HID propietario `04 00 00 84` al pulsar Fn+F1 y que la app lo reciba con la ventana abierta (también en segundo plano).
8. La detección de juegos reales: que el `.exe` añadido sea el que queda en primer plano (y no un launcher), que alt-tab aplique/restaure los perfiles y que los cambios de corriente/batería durante el juego se comporten como en las pruebas.
9. Que `CallNtPowerInformation(ProcessorInformation)` devuelva frecuencia actual y máxima útiles en el AORUS, y que la carga del test térmico (un hilo por procesador lógico) mida temperaturas, RPM, enfriamiento y límite correctamente en el portátil.
10. El menú contextual de la bandeja y el globo de avisos con clic real en el escritorio del usuario.
11. La calibración de curva real solo con CPU: que las fases se completen en los tiempos previstos, que la curva resultante mantenga el objetivo y que el límite de aborto y la restauración a Normal funcionen con el hardware real.
12. La calibración con un **juego o benchmark de GPU en marcha**: que la temperatura de GPU sea realmente leída, que la GPU pueda marcar el control y que la curva resultante mantenga temperaturas y ruido aceptables al volver a jugar. La app no genera esa carga de GPU.
13. Repetibilidad y estabilidad de la curva calibrada: que no provoque oscilaciones de RPM ni sobrecalentamiento en cargas mixtas, y que la opción **Restaurar curva anterior** deje el firmware y los ajustes como estaban.
14. El HUD sobre un juego real: que se mantenga encima en ventana sin bordes, que se pueda arrastrar y ocultar, y que no interfiera con juegos en pantalla completa exclusiva.
15. El registro térmico en sesiones largas: cambio de día, tamaño de archivo, bloqueo por Excel y que siga escribiendo con la ventana en la bandeja y con `--tray`.
16. El inicio con Windows desde la app elevada: creación real de la tarea con `RunLevel` alto, arranque en el siguiente inicio de sesión sin UAC, apertura de la instancia existente, cambio de ruta del ejecutable y eliminación de la tarea.
17. El enlace de energía en el AORUS con perfiles reales y automatización: que los cambios de perfil cambien el modo de Windows, que se restaure al desactivar o cerrar y cómo se comporta si la app se cierra de forma forzada.
18. La convivencia del HUD, del registro y de la tarea programada con las políticas de seguridad o antivirus del equipo del usuario.
19. La actualización automática completa desde una copia instalada en `Program Files` con UAC real y una release estable superior, incluyendo cancelación de UAC, error de hash, pérdida de red, reinicio automático y convivencia con la tarea de inicio con Windows.
20. La actualización real entre dos releases estables (1.5.0 → 1.6.0) en el AORUS físico, dejando la app cerrada y el perfil Normal restaurado durante el cambio.
21. Que las teclas Fn de brillo del teclado físico del AORUS envíen los informes HID `04 00 00 7D` y `04 00 00 7E`, que la app los reciba (también en bandeja) y que el brillo del panel cambie de verdad, tanto por WMI como por el plan de energía si WMI no está expuesto.
22. Que el volumen y el silencio de Core Audio cambien el audio real del AORUS, que las teclas de volumen de Windows muestren el OSD propio y que el OSD no robe el foco ni interfiera con juegos.
23. Que la app y el `OSDwindow.exe` de ControlCenter no se ejecuten a la vez (aplicarían el brillo dos veces) y que la desinstalación deje el estado del equipo como estaba.

### Lista de comprobación en el portátil

1. Ejecutar `Diagnostico-WMI.ps1` como administrador y guardar el informe.
2. Abrir la app como administrador y confirmar “WMI conectado”.
3. Anotar temperaturas y RPM de reposo.
4. Aplicar Normal y comprobar que la salida figura como automática.
5. Aplicar Manual 50 % y confirmar cambio de RPM/ruido.
6. Volver a Normal.
7. Aplicar Mi curva y confirmar que el perfil pasa a “Mi curva” y que la salida cambia según la temperatura.
8. Activar una carga ligera y comprobar que el guardián salta al superar el umbral.
9. Volver a Normal y pulsar Fn+F1 dos veces: “Máximo F1 / Salida 100 %” y luego el perfil anterior. Repetir con Manual para comprobar la restauración de su porcentaje.
10. En Automatizar, elegir 15 minutos para Fn+F1, pulsar Fn+F1 y comprobar la cuenta atrás y la restauración automática. Volver a “Hasta pulsar Fn+F1 otra vez”.
11. Probar “Máximo temporal ahora” con 5 minutos y “Cancelar máximo temporal”; repetir desde la bandeja.
12. Desenchufar y enchufar con la automatización activada (Silencioso/Normal). Añadir el `.exe` de un juego real, abrirlo, comprobar la aplicación del perfil y la vuelta al base. Cambiar el perfil a mano durante el juego y comprobar que no se revierte.
13. Con “Mantener en bandeja al cerrar” activado, cerrar la ventana: debe seguir el icono y el control. Reabrir, comprobar el tooltip y aplicar un perfil desde el menú.
14. En Test térmico, lanzar 30 s, comprobar carga, enfriamiento y veredicto; detener y cancelar al cerrar a bandeja. Exportar el CSV y abrirlo.
15. En **Calibrar curva**, probar primero con CPU (objetivo 80 °C, fases de 30 s). Verificar las cuatro fases, el resultado, que la curva se aplica como “Mi curva” y que “Restaurar curva anterior” devuelve la curva previa.
16. Repetir la calibración con el juego o un benchmark de GPU en marcha. Comprobar que “GPU ahora” muestra temperatura, que el resultado indica la GPU máxima y las muestras en que mandó la GPU, y que la curva aplicada mantiene temperaturas razonables al jugar.
17. Con una calibración en curso, pulsar **Normal** en la cabecera: debe detenerse, restaurar el perfil y no dejar curva nueva. Repetir con **Detener**: debe volver al perfil anterior.
18. Abrir Diagnóstico y exportar el informe: deben aparecer automatización, alimentación, máximo temporal, test, calibración y su último resultado, reglas, preferencia de bandeja y frecuencia actual/máxima.
19. Cerrar con **Salir (restaurar Normal)** desde la bandeja y confirmar en el registro que se restauró Normal.
20. Activar el **HUD** desde Sistema; arrastrarlo, abrir la ventana principal con doble clic, cambiar de perfil con el botón derecho, ocultarlo con **×** y comprobar que sigue visible con la app en la bandeja. Probar también con un juego en ventana sin bordes.
21. Activar el **registro térmico** en Sistema; comprobar que el CSV crece cada 1 s (una fila por lectura), que sigue creciendo con la ventana en la bandeja, exportar el archivo del día, abrir la carpeta y cerrar la app para comprobar que deja de escribir.
22. Mover la app a una carpeta solo de administradores, activar **Iniciar con Windows en la bandeja**, cerrar sesión y volver a entrar: debe arrancar oculto sin UAC. Abrir la app de nuevo y comprobar que aparece la ventana existente. Desactivar la opción y confirmar que la tarea desaparece del Programador de tareas.
23. Activar el **enlace de energía de Windows** y cambiar Normal → Silencioso → Gaming → Normal: comprobar en Windows que el modo cambia a Equilibrado → Mejor eficiencia → Mejor rendimiento → Equilibrado. Desactivar el enlace o cerrar la app y verificar que vuelve el modo original.
24. Revisar que el cierre normal de la app restaura Normal en el firmware, restaura el modo de energía enlazado y cierra el CSV; si se fuerza el cierre, comprobar el estado en que queda el sistema.
25. En **Sistema → Actualizaciones**, comprobar “Estás al día” con la 1.6.0. Desde la 1.5.0 publicada, probar Buscar → Descargar → Instalar y reiniciar, aceptar la confirmación y comprobar que la app se cierra, instala, se vuelve a abrir con la versión nueva y conserva ajustes, HUD, inicio con Windows y modo de energía original. Repetir con la tarea de inicio activa.
26. En una copia portátil, comprobar que detecta la versión nueva sin descargar ni instalar, que **Ver release** abre GitHub y que desactivar **Automática** evita las comprobaciones tras reiniciar.
27. En **Brillo y sonido**, mover el deslizador y pulsar −/+ de brillo y volumen; comprobar el cambio real, el OSD, y que el valor vuelve al original al restaurarlo a mano. Con el portátil en la bandeja, pulsar las teclas Fn de brillo y las teclas de volumen de Windows.
28. Pulsar **Probar indicador de brillo** y **Probar indicador de volumen**: debe verse el OSD sin cambiar el equipo y sin que la ventana activa pierda el foco. Comprobar que se oculta a los 1,4 s y que no aparece en la barra de tareas.
29. Repetir la prueba de brillo y volumen con ControlCenter cerrado y, después, con ControlCenter y su OSD abiertos, para documentar el conflicto de doble cambio de brillo y evitar tenerlos activos a la vez.

Si el paso 1 no muestra las clases WMI, no continuar con los perfiles Manual/Turbo ni con la calibración.

## 7. Artefactos y hashes

- Distribución portátil: `dist\Aorus15GThermal-1.6.0-win-x64.zip` (incluye la app, el ayudante, documentación, capturas y licencias).
- Instalador: `dist\Aorus15GThermal-Setup-1.6.0.exe`.
- Manifiesto del actualizador: `dist\update.json`.
- Hashes de la release (instalador, ZIP, ejecutable y manifiesto): `dist\SHA256SUMS-1.6.0.txt`.
- SHA-256 del ejecutable: `dist\Aorus15GThermal\SHA256SUMS.txt` (también dentro del ZIP).
- SHA-256 del ZIP: `dist\Aorus15GThermal-1.6.0-win-x64.zip.sha256`, junto al ZIP.
- SHA-256 del instalador: `dist\Aorus15GThermal-Setup-1.6.0.exe.sha256`, junto al instalador.
- El ejecutable no está firmado con un certificado de código; SmartScreen puede mostrar un aviso. Verifica el hash antes de ejecutarlo.
