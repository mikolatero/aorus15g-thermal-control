# Instalación y uso

## 1. Requisitos

- Portátil **GIGABYTE AORUS 15G YC** con la interfaz ACPI-WMI de Gigabyte expuesta en `root\WMI`. El modelo exacto aparece en el informe de diagnóstico.
- Windows 10 u 11 de 64 bits.
- Permisos de administrador. La app los solicita al arrancar (`requireAdministrator`).
- No se necesita .NET instalado: el ejecutable es autocontenido.
- No hace falta ControlCenter. No lo ejecutes a la vez que esta aplicación.

> La aplicación no flashea la BIOS ni actualiza el EC. La BIOS personalizada con menús desbloqueados no es un requisito; la app solo necesita que el firmware exponga las clases WMI.

## 2. Instalación

### Instalador (recomendado)

1. Ejecuta `Aorus15GThermal-Setup-1.6.0.exe` y acepta la elevación de administrador. Si aparece SmartScreen porque el instalador no está firmado, revisa el origen y usa “Más información → Ejecutar de todas formas” solo si confías en el archivo.
2. El asistente pide la carpeta de instalación. La recomendada es `C:\Program Files\Aorus15GThermal`. Puedes marcar un acceso directo en el escritorio; los accesos del menú Inicio se crean siempre.
3. Al terminar puedes marcar **Ejecutar AORUS 15G Thermal Control**.

El instalador copia la app, el ayudante de actualizaciones, el manual, las capturas, las licencias, `README.md` y el script de diagnóstico. No instala un servicio ni ControlCenter. Al abrir la app desde el acceso directo, Windows pedirá UAC y la app aplicará el perfil **Normal**; si marcas ejecutarla al terminar el instalador, se abrirá ya elevada. Instalar en `Program Files` es también la ubicación recomendada si vas a activar el **inicio con Windows**.

Para **actualizar** desde una copia instalada, abre **Sistema → Actualizaciones**, pulsa **Buscar actualizaciones** y, si hay una versión estable nueva, usa **Descargar** y después **Instalar y reiniciar**. La app pide confirmación, cierra de forma ordenada, ejecuta el instalador con el perfil Normal restaurado y vuelve a abrir la nueva versión. Conserva los ajustes de `%ProgramData%\Aorus15GThermal`. El detalle está en [ACTUALIZACIONES.md](ACTUALIZACIONES.md).

También puedes **actualizar manualmente**: cierra la app y ejecuta el instalador de la versión nueva sobre la carpeta anterior. Las versiones publicadas están en [Releases](https://github.com/mikolatero/aorus15g-thermal-control/releases/latest). La 1.6.0 muestra “Estás al día” hasta que se publique una release estable posterior. Una copia **portátil** no se actualiza en caliente: abre la release y ejecuta el instalador nuevo.

Para **desinstalar**, cierra la app y usa **Configuración → Aplicaciones → AORUS 15G Thermal Control → Desinstalar**, o el acceso **Desinstalar** del menú Inicio. El desinstalador borra la carpeta de instalación, los accesos directos y, si estaba activada, la tarea programada `Aorus15GThermal` del inicio con Windows. También elimina la carpeta `%ProgramData%\Aorus15GThermal\Updates` con instaladores descargados y el ayudante. No borra los ajustes, logs ni CSV de `%ProgramData%\Aorus15GThermal`. Si quieres eliminarlos también, bórralos a mano después.

```text
%ProgramData%\Aorus15GThermal
```

### ZIP portátil

1. Descomprime `Aorus15GThermal-1.6.0-win-x64.zip` en una carpeta local con permisos de escritura, por ejemplo `C:\Tools\Aorus15GThermal`.
2. Ejecuta `Aorus15GThermal.exe` y acepta la elevación de administrador.
3. La app abre en **Resumen térmico** y aplica al firmware el perfil **Normal**.

No hay servicio permanente en ninguna de las dos formas. Para retirar el ZIP portátil: cierra la app, borra la carpeta de la aplicación y, si quieres eliminar también preferencias, registros y CSV, borra:

```text
%ProgramData%\Aorus15GThermal
```

La copia portátil puede consultar si hay una versión nueva, pero no descarga ni instala en caliente: abre la release y ejecuta el instalador. La actualización automática solo se ofrece en una copia instalada por el instalador.

El modo demo usa una carpeta separada (`Aorus15GThermal-Demo`) para no mezclar sus ajustes con los reales.

## 3. Primera puesta en marcha

1. Comprueba en la cabecera que aparece **WMI conectado** en verde. Si aparece **WMI no disponible**, ve al apartado 8.
2. En **Resumen térmico** deben verse temperaturas de CPU y GPU y los RPM de ambos ventiladores. Si algún dato falta, la app usa NVAPI, LibreHardwareMonitor o ACPI según lo disponible.
3. Pulsa el botón ámbar **Normal** de la cabecera. Debe aparecer el aviso “Perfil Normal restaurado”.
4. Ve a **Ventiladores**, elige **Manual**, ajusta al 50 % y pulsa **Aplicar 50 %**. Los ventiladores deberían cambiar de forma audible en unos segundos; la cabecera mostrará “Manual” y “Salida 50 %”.
5. Pulsa **Normal** para volver al control automático del firmware.
6. Prueba **Silencioso**, **Gaming**, **Turbo** y **Auto limitado** de uno en uno, volviendo a Normal entre ellos. No uses Turbo durante periodos largos sin necesidad.
7. Con la app abierta, pulsa **Fn+F1**. La cabecera debe mostrar “Máximo F1” y “Salida 100 %”. Púlsalo otra vez y debe volver al perfil anterior. Si no ocurre nada, anótalo para la validación del teclado físico: el atajo depende del informe HID del teclado y no de un hotkey estándar de Windows.
8. En **Automatizar**, comprueba el estado de la alimentación (corriente o batería) y prueba a desenchufar y volver a enchufar el portátil: con los ajustes por defecto debe aplicar **Silencioso** con batería y **Normal** con corriente.
9. En **Test térmico**, lanza primero una carga de **30 segundos** y espera al resultado. Más adelante puedes repetirlo con 1 o 3 minutos.
10. En **Calibrar curva**, elige objetivo **80 °C** y fases de **30 s** para una primera prueba. Si quieres que la GPU participe, abre tu juego o un benchmark de GPU y déjalo en marcha durante el benchmark de CPU. Al terminar se aplicará la curva obtenida; revisa el resultado y, si no te convence, pulsa **Restaurar curva anterior**.
11. En **Sistema** puedes probar el **HUD compacto**, activar el **registro térmico continuo**, crear el **inicio con Windows en la bandeja** y enlazar el **modo de energía de Windows**. Si activas el inicio con Windows, la app solo arrancará en bandeja en el siguiente inicio de sesión.
12. En **Sistema → Actualizaciones**, pulsa **Buscar actualizaciones**. La 1.6.0 mostrará “Estás al día” hasta que exista una release estable posterior. Si desmarcas **Automática**, solo se comprobará cuando pulses el botón.
13. En **Brillo y sonido**, prueba los deslizadores, los botones y el silencio. Pulsa **Probar indicador de brillo** y **Probar indicador de volumen** para ver el OSD sin cambiar el brillo ni el volumen.

Si los ventiladores no cambian con Manual, no insistas con Turbo: exporta el informe de **Diagnóstico** y revisa la sección 8.

## 4. Pantallas

La ventana tiene nueve pantallas. En la barra lateral están **Resumen**, **Ventiladores**, **Mi curva**, **Calibrar curva**, **Automatizar**, **Test térmico**, **Diagnóstico**, **Sistema** y **Brillo y sonido**; con el teclado puedes saltar con `Ctrl+1`…`Ctrl+9`.

### Resumen térmico

- Dos indicadores circulares: temperatura de CPU y GPU.
- Tarjeta de ventilación: RPM de ambos ventiladores, perfil activo y salida efectiva.
- Gráfica de los últimos 6 minutos (CPU en cian, GPU en ámbar).
- Tarjetas inferiores: carga de CPU, frecuencia base, uso de RAM y estado del guardián térmico.

### Control de ventiladores

| Perfil | Comportamiento |
|---|---|
| **Normal** | Curva automática de fábrica. Perfil seguro por defecto. |
| **Silencioso** | Reduce el objetivo térmico de la GPU y prioriza el bajo ruido. |
| **Gaming** | Curva automática más agresiva. |
| **Turbo** | Ambos ventiladores fijos al 100 % (byte 229). No recomendado de forma permanente. |
| **Manual** | Velocidad fija de ambos ventiladores entre 30 % y 100 %, en pasos de 5 %. |
| **Auto limitado** | Curva automática del firmware con un techo de velocidad configurable. |

Los perfiles Normal/Silencioso/Gaming/Turbo se aplican al pulsar la tarjeta. Manual y Auto limitado muestran el control deslizante; el cambio no se envía al firmware hasta pulsar el botón de aplicar.

El botón **Normal** de la cabecera está siempre disponible y es la forma más rápida de volver a un estado seguro.

#### Atajo Fn+F1

- **Primera pulsación**: fija ambos ventiladores al 100 % de forma temporal. La cabecera muestra “Máximo F1” y el perfil anterior no se pierde.
- **Segunda pulsación**: restaura el perfil anterior. Si era Mi curva, se recalcula con la temperatura actual; si era Manual o Auto limitado, recupera su porcentaje.
- **Duración**: en **Automatizar** puedes elegir “Hasta pulsar Fn+F1 otra vez” (por defecto) o un temporizador de 5, 10, 15 o 30 minutos. Si hay temporizador, el máximo se restaura solo al vencer. La cabecera muestra una cuenta atrás.
- Si ya estás en Turbo o el guardián térmico está activo, Fn+F1 no cambia nada (ya están al 100 %).
- El atajo se recibe como raw input HID aunque la ventana no esté en primer plano, siempre que la app siga abierta. No funciona si la app está cerrada.
- No modifica los ajustes guardados. Se cancela al elegir cualquier perfil en la interfaz, al vencer el temporizador o al salir de la aplicación.
- Al salir de verdad con Fn+F1 activo se restaura Normal aunque hayas desactivado “Restaurar Normal al cerrar”. Cerrar la ventana a la bandeja no sale de la app y no restaura el perfil.

ControlCenter usa para esto la misma página de uso HID propietaria (`0xFF02`, uso `1`) y el informe de 4 bytes `04 00 00 84`. No es un atajo estándar de Windows ni una orden directa del EC. La implementación está en `FnF1Hotkey.cs` y su estado aparece en Diagnóstico (“Atajo Fn+F1: activo”).

### Mi curva

1. Arrastra un punto para cambiar su temperatura (eje X) y su velocidad (eje Y).
2. Haz clic en una zona vacía del gráfico para añadir un punto (máximo 8).
3. Haz clic derecho sobre un punto, o pulsa `Supr` con el punto seleccionado, para eliminarlo (mínimo 2).
4. Con el punto seleccionado también funcionan las flechas: izquierda/derecha cambian la temperatura 1 °C; arriba/abajo cambian la velocidad 5 %.
5. Los botones **Equilibrio**, **Silencio** y **Rendimiento** cargan curvas predefinidas.
6. Pulsa **Aplicar mi curva** para sustituir el perfil activo por la curva personalizada.

La curva es monotónica: la velocidad nunca disminuye al aumentar la temperatura. La app redondea las temperaturas a 1 °C y la velocidad a pasos de 5 %. En el ejemplo por defecto, 68 °C corresponde a 50 %. La curva (y el guardián) usan como entrada la temperatura **mayor entre CPU y GPU**, igual que la calibración.

Comportamiento temporal:

- **Subida**: inmediata en la siguiente lectura (cada 1 s).
- **Bajada**: tras 4 lecturas consecutivas con un objetivo inferior (≈4 s).
- **Sin temperatura fiable**: tras 3 lecturas (≈3 s) la app pausa la curva y aplica Normal al firmware. Al recuperar sensores, reanuda la curva.

Guardián térmico:

- Activable/desactivable con el interruptor.
- Umbral configurable entre 80 y 100 °C; por defecto 93 °C.
- Entra tras 2 lecturas consecutivas en o por encima del umbral (≈4 s) y fuerza el 100 %.
- Sale cuando la temperatura permanece 10 lecturas (≈10 s) por debajo de `umbral − 8 °C`.
- Si no hay temperatura fiable durante 15 lecturas (≈15 s), vuelve a Normal.
- En el perfil Turbo no hace falta que entre: ya está al 100 %.

La opción **Restaurar Normal al cerrar** está activada por defecto. Si se desactiva, al salir de verdad de la app el firmware conserva el último estado fijo o turbo. No se recomienda desactivarla.

### Calibrar curva

La pantalla **Calibrar curva** es un benchmark de CPU por fases que busca automáticamente una curva de ventiladores para tu objetivo. La curva se aplica y se guarda como **Mi curva** al terminar; no es un test de estabilidad del juego ni un benchmark de GPU.

- **Objetivo**: 70, 75, 80 o 85 °C (por defecto 80 °C).
- **Duración por fase**: 20, 30, 45 o 60 s. Hay cuatro fases de carga de CPU: **25, 50, 75 y 100 %**. La carga se genera con hilos de cálculo en todos los procesadores lógicos.
- **Convergencia**: si al terminar una fase la temperatura de control sigue por encima del objetivo + 2 °C, la app prolonga la fase en bloques de 6 s hasta un máximo de 30 s. Si ni así se alcanza el objetivo, la calibración se detiene y no aplica ninguna curva.
- **Búsqueda de velocidad**: en cada fase se busca la velocidad mínima de ventilador que mantiene la temperatura de control en el objetivo. La app parte de la velocidad que sugiere tu curva actual (con un mínimo del 50 % al empezar; 100 % si la temperatura ya está cerca del objetivo). Si la temperatura se pasa, sube el ventilador (10 % cada 4 s; 15 % de forma urgente cuando se aleja mucho del objetivo: objetivo + 6 °C con la tolerancia de ±2 °C) y, si sobra margen después de los primeros 8 s, lo baja un 5 % cada 4 s. Al cerrar la fase se guarda el punto temperatura → velocidad.
- **Temperatura de control**: la **mayor entre CPU y GPU**, igual que la que usa la curva al aplicarse. La pantalla muestra CPU, GPU, temperatura de control, ventilador y fase. El resultado indica las temperaturas máximas de CPU y GPU y en cuántas muestras la GPU marcó el control.
- **Calor de la GPU**: la app **no genera carga de GPU propia**. Para que el calor real de la GPU entre en la calibración, abre tu juego o un benchmark de GPU y déjalo en marcha mientras la app hace el benchmark de CPU. Si la GPU está fría, la curva se basará principalmente en la CPU. El resultado queda guardado como una curva para esa carga; repítelo con el juego que uses para afinar la curva a ese caso.
- **Curva obtenida**: se construye con 2 a 8 puntos, temperaturas crecientes y velocidad no decreciente. Si la temperatura más baja medida está por encima de 45 °C, añade un punto seguro a 40 °C con 30 %. Por encima del objetivo añade una rampa hasta el 100 %. Los pasos de temperatura y velocidad se redondean a 1 °C y 5 %, respectivamente.
- **Aplicación**: al completarse, la nueva curva sustituye a **Mi curva**, se aplica al firmware y se guarda en la configuración. **Restaurar curva anterior** deshace la última calibración aplicada (mientras la app siga abierta). Si la curva se aplicó pero cierras la app, la curva anterior ya no estará disponible para restaurar desde la interfaz.
- **Cancelar o detener**: **Detener** restaura el perfil que estaba activo antes de iniciar la calibración. Cerrar la ventana a la bandeja o salir de la app cancela el benchmark; con la bandeja, además, la app sigue abierta. El botón **Normal** de la cabecera también detiene la calibración y aplica Normal de inmediato.
- **Seguridad**: durante la calibración se bloquean los cambios de perfil, Fn+F1, el inicio del test térmico, la edición de la curva y el cambio de umbral del guardián; la automatización queda en pausa. La calibración gobierna el ventilador con su propia búsqueda, pero usa un límite de aborto calculado: por ejemplo, con objetivo 80 °C y guardián a 93 °C, el límite es 90 °C. Si se alcanza, el benchmark se detiene, se restaura Normal y no se aplica ninguna curva nueva. El guardián no dispara el 100 % durante la calibración; el límite de aborto cumple esa función.
- **Resultado**: la tarjeta muestra “Curva obtenida” o “Calibración no completada”, las temperaturas máximas de CPU y GPU, las fases con su velocidad y temperatura, el número de puntos y las notas. La gráfica se actualiza al cerrar cada fase y al terminar.

Los puntos son aproximados: dependen de la inercia térmica, de la carga real, de la temperatura ambiente y de la refrigeración. Si tu objetivo no es alcanzable, la app lo dice y no aplica una curva que no pueda cumplirlo. Antes de usarla para jugar, comprueba que las temperaturas se mantienen dentro de lo esperado y que el ruido es aceptable.

### Automatizar

La pantalla **Automatizar** reúne los perfiles automáticos, la preferencia de bandeja y el temporizador de Fn+F1. Los ajustes se guardan al cambiarlos.

#### Perfiles automáticos por alimentación

- Interruptor **Perfiles automáticos** (activado por defecto).
- **Con corriente**: perfil que se aplica al enchufar. Por defecto **Normal**.
- **Con batería**: perfil que se aplica al desenchufar. Por defecto **Silencioso**.
- Ambas listas permiten **No cambiar**, además de Normal, Silencioso, Gaming, Turbo, Manual, Auto limitado y Mi curva. Manual y Auto limitado usan el último porcentaje aplicado; Mi curva necesita una temperatura fiable.
- El cambio se aplica al detectar la transición corriente ↔ batería, no en cada lectura. Si la alimentación no se puede consultar, se mantiene el perfil actual.
- La pantalla muestra el estado detectado (“con corriente” o “con batería”).

#### Reglas por juego

- En **Reglas por juego** elige el perfil en la lista y pulsa **Añadir juego…**; selecciona el `.exe` del juego. Se guarda solo el nombre del ejecutable, no la ruta.
- Se aplica la regla cuando ese ejecutable está **en primer plano** (la ventana activa). Al volver a otra ventana, la app aplica el **perfil base de la alimentación actual**; si ese perfil está en “No cambiar”, restaura el perfil que había antes de abrir el juego.
- Si cambias de perfil manualmente mientras el juego está activo, la app respeta ese cambio y no lo revierte al salir.
- Si cambias entre corriente y batería durante el juego, el juego conserva su perfil; el perfil base nuevo se aplica al salir.
- Un launcher no dispara la regla: tiene que ser el proceso del juego el que esté en primer plano. Añade el `.exe` real que aparece como ventana activa.
- Para quitar una regla, pulsa **Quitar** en su fila. La lista admite rueda del ratón si hay muchas reglas.
- Las reglas se desactivan al apagar **Perfiles automáticos**. No se aplican mientras el guardián térmico, un máximo temporal de Fn+F1, un test térmico o una calibración de curva estén activos.

#### Bandeja y temporizador

- **Mantener en bandeja al cerrar** (activado por defecto): cerrar la ventana la oculta y la app sigue controlando los ventiladores. Para salir de verdad usa **Salir (restaurar Normal)** en el menú del icono de la bandeja. Si lo desactivas, cerrar la ventana sale de la app y aplica la opción general de restauración de Normal.
- **Duración de Fn+F1**: “Hasta pulsar Fn+F1 otra vez” o 5, 10, 15, 30 minutos. Esta duración se aplica a las pulsaciones del atajo Fn+F1. Los botones **Máximo temporal ahora** y el submenú de la bandeja llevan ya su propio tiempo: 5, 10, 15 o 30 minutos, o “Hasta pulsar Fn+F1 otra vez”.
- **Máximo temporal ahora**: botones de 5, 10, 15 y 30 minutos y **Cancelar máximo temporal y volver al perfil anterior**. Es equivalente a los elementos del submenú “Máximo temporal (Fn+F1)” de la bandeja.
- El estado del máximo temporal se muestra en la tarjeta y en la cabecera, con cuenta atrás cuando hay temporizador.

### Bandeja del sistema

Con la app en ejecución aparece un icono en la bandeja del sistema. El texto que muestra al pasar el ratón resume el estado: `CPU xx° · GPU xx° · perfil` (o “Guardián”/“Máximo F1”/“Calibrando” cuando corresponde).

El menú del icono ofrece:

- **Abrir AORUS 15G · Thermal Control** y una línea de estado.
- Aplicar directamente **Normal**, **Silencioso**, **Gaming**, **Turbo** o **Mi curva**.
- **Máximo temporal (Fn+F1)**: 5, 10, 15 o 30 minutos, “Hasta pulsar Fn+F1 otra vez” y **Cancelar máximo temporal**.
- **Mostrar HUD compacto**: muestra u oculta el HUD siempre encima.
- **Salir (restaurar Normal)**: cierra la aplicación de verdad y restaura Normal en el firmware.

Al hacer doble clic en el icono se abre la ventana. Los avisos (perfil aplicado, fin del temporizador, errores) se muestran como globo de la bandeja si la ventana está oculta. La recepción real del menú de bandeja no se pudo probar con clics físicos en el equipo de desarrollo; el menú, el icono y la ocultación se verificaron en modo simulación (véase `docs/VERIFICACION.md`).

Cerrar la ventana a la bandeja **no** restaura Normal: la app sigue en ejecución y controlando. Si hay un test térmico o una calibración en curso, se cancelan al ocultar la ventana. Para terminar de verdad usa **Salir**; entonces se aplica la restauración configurada (Normal por defecto, o el perfil que elijas si la desactivaste).

### Test térmico

La pantalla **Test de salud térmica** sirve para medir cómo refrigera el portátil bajo carga sostenida.

- **Duración**: 30 segundos, 1 minuto o 3 minutos.
- **Iniciar test** lanza una carga de CPU de cálculo en coma flotante con un hilo por procesador lógico. Se aplica durante la fase de carga y se detiene automáticamente al acabar.
- **Fases**: carga (calentamiento) y enfriamiento. El enfriamiento termina cuando la temperatura de CPU vuelve a la inicial + 5 °C o, como máximo, a los 60 s.
- **Guardián térmico**: sigue activo durante el test, aunque el test bloquea los cambios de perfil y las pulsaciones de Fn+F1 mientras dura. En el resultado se indica si el guardián llegó a activarse.
- **Métricas**: temperatura actual, pico, media de carga, RPM máximos, frecuencia actual y máxima notificada, y tiempo de enfriamiento.
- **Detección de limitación térmica** (orientativa): se marca si la CPU está a **90 °C o más** y la media móvil de dos muestras de frecuencia cae un **10 % o más** respecto al máximo sostenido, tras los primeros 5 s de calentamiento. Si no se puede leer la frecuencia, el veredicto de limitación es “no determinada”; no se inventa. La detección no sustituye una medida de laboratorio.
- **Veredictos**: “Muy bueno” (pico < 82 °C), “Correcto” (82–89,9 °C), “Temperatura alta” (≥ 90 °C), “Revisar refrigeración” (limitación detectada o pico ≥ 95 °C), “Cancelado” y “Sin datos de temperatura”.
- **Exportar CSV**: guarda el último resultado con cabecera de metadatos (`#`), separador `;`, decimales según la configuración regional de Windows y BOM UTF-8 para que Excel abra bien los acentos. Incluye todas las muestras (tiempo, fase, temperaturas, frecuencia, RPM, carga, guardián y limitación).
- **Cancelación**: el botón **Detener** cancela el test; también se cancela al cerrar la ventana a la bandeja o al salir de la app. Un resultado cancelado no es un test completo.

El test es una carga intensiva de CPU. Úsalo solo con el portátil ventilado, sin tapar las rejillas y con la alimentación conectada. Detenlo si observas temperaturas anómalas, olor o comportamiento extraño.

### Diagnóstico

Al entrar se genera un informe con:

- modelo, BIOS, SO y versión de .NET;
- perfil, guardián, salida efectiva y origen de sensores;
- presencia de `GB_WMIACPI_Set` y `GB_WMIACPI_Get`, número de instancias y lista de métodos con sus parámetros;
- resultado de lecturas directas de los getters;
- estado de NVAPI, LibreHardwareMonitor y ACPI térmico;
- automatización, alimentación, juego activo, máximo temporal, test térmico, calibración de curva y su último resultado, reglas, preferencia de bandeja y frecuencia actual/máxima;
- configuración y últimas entradas del registro.

**Actualizar diagnóstico** vuelve a consultar WMI. **Exportar informe…** guarda un TXT; **Copiar informe** lo copia al portapapeles. No se incluyen nombre de usuario ni número de serie.

### Sistema

La pantalla **Sistema** reúne el HUD, el inicio con Windows, el enlace con el modo de energía de Windows, el registro térmico continuo y las actualizaciones.

#### HUD compacto

- Se activa con **HUD compacto siempre encima** o con **Mostrar HUD compacto** en el menú de la bandeja.
- Es una ventana pequeña, sin marco y siempre encima, con CPU, GPU, perfil, salida y RPM de los dos ventiladores. No aparece en la barra de tareas ni en Alt+Tab y no roba el foco al mostrarse.
- Se arrastra con el botón izquierdo. El botón derecho abre un menú con los perfiles, la ventana principal y **Ocultar HUD**; el doble clic abre la ventana principal y la **×** oculta el HUD.
- Sigue visible si cierras la ventana a la bandeja. Se oculta al salir de la app. La posición no se guarda entre reinicios.
- Funciona también en modo demo.

#### Registro térmico continuo

- Activa el interruptor de **Registro térmico continuo**. La app escribe una fila por lectura del controlador (cada segundo) en un CSV diario dentro de `%ProgramData%\Aorus15GThermal\logs\thermal-YYYYMMDD.csv`.
- Columnas: fecha y hora, CPU, GPU, temperatura máxima, RPM de ambos ventiladores, perfil, salida, guardián, máximo temporal, calibración, test térmico, alimentación, carga de CPU, frecuencia actual, frecuencia máxima y fuente. Separador `;`, BOM UTF-8 y decimales según la configuración regional.
- Sigue registrando con la ventana oculta en la bandeja o si la app se inicia con `--tray`. Si cierras la app, deja de registrar; al día siguiente crea otro archivo. No hay rotación ni borrado automático: los CSV se quedan en la carpeta de registros hasta que los borres.
- **Exportar registro de hoy…** copia el CSV diario actual a la ruta que elijas. **Abrir carpeta** abre la carpeta de registros en el Explorador de Windows.
- La app muestra las muestras y las medias/máximos de esta sesión de registro. Si otro programa bloquea el CSV (por ejemplo, Excel), la escritura puede fallar: la app deja de escribir hasta que se libere, muestra el último error y lo reintenta en la siguiente lectura.

#### Inicio con Windows en la bandeja

- La opción **Iniciar con Windows en la bandeja** crea una tarea programada llamada `Aorus15GThermal` para el usuario actual. Se ejecuta al iniciar sesión, con token interactivo y privilegios altos, y lanza `Aorus15GThermal.exe --tray`; así arranca oculta en la bandeja sin pedir UAC en cada inicio de sesión.
- Si la app ya está en ejecución y la vuelves a abrir, se muestra la ventana existente en lugar de negarte el acceso o cerrar la nueva.
- La tarea se activa en el siguiente inicio de sesión. Desactivar la opción elimina la tarea. La tarea es del usuario actual y no se crea en modo demo ni si no se ejecuta el `Aorus15GThermal.exe` publicado.
- Si mueves la carpeta de la app, desactiva y vuelve a activar la opción para actualizar la ruta. Si vas a borrar la app, desactívala antes; si ya borraste el ejecutable, elimina la tarea `Aorus15GThermal` desde el Programador de tareas de Windows.
- Crear o eliminar la tarea requiere los permisos de administrador que ya pide la app. Si Windows la rechaza, la interfaz muestra el error y la opción vuelve a su estado anterior.

#### Modo de energía de Windows

- La opción **Enlazar el modo de energía de Windows con el perfil de ventiladores** aplica también un modo de energía del sistema cuando cambia el perfil activo:

| Perfil de ventiladores | Modo de energía de Windows |
|---|---|
| Silencioso | Mejor eficiencia |
| Normal, Manual, Auto limitado, Mi curva | Equilibrado |
| Gaming, Turbo | Mejor rendimiento |

- El enlace se aplica al iniciar la app (si está activado), al cambiar de perfil desde la ventana, la bandeja, la automatización o al terminar una calibración. El máximo temporal de Fn+F1 no cambia el perfil base y, por tanto, no cambia el modo de energía.
- La tarjeta muestra el modo de energía actual de Windows. Al desactivar el enlace o al cerrar la app se restaura el modo que estaba activo al iniciarla. Si la app se cierra de forma forzada, Windows puede quedarse con el último modo aplicado.
- Afecta al rendimiento y al consumo de todo el sistema, no solo a esta app. No modifica el perfil de firmware ni los límites de potencia, no hace overclocking y no cambia los planes de energía clásicos. Si Windows no expone la API de modos de energía (overlay), la opción queda deshabilitada.
- En modo demo no se aplica para no cambiar la configuración del equipo.

#### Actualizaciones

- La tarjeta **Actualizaciones** muestra la versión instalada y consulta la última release estable del repositorio mediante el manifiesto `update.json`. La opción **Automática** está activada por defecto y comprueba al arrancar, como máximo una vez cada 24 h. **Buscar actualizaciones** hace una comprobación manual.
- Si hay una versión más nueva, **Descargar** obtiene el instalador y comprueba su tamaño y SHA-256. Después **Instalar y reiniciar** pide confirmación y cierra la app de forma ordenada para instalar y volver a abrirla; no se instala nada sin tu confirmación. Antes de continuar debes detener cualquier test térmico o calibración activos.
- El ayudante de actualización vive en `%ProgramData%\Aorus15GThermal\Updates`, comprueba de nuevo el SHA-256 y ejecuta el instalador en silencio. Si algo falla o se cancela el UAC, vuelve a abrir la versión anterior. Su registro está en `logs\updater.log`.
- En una copia portátil verás la nueva versión, pero el botón abre la release para actualizar manualmente; no se sobrescriben archivos portátiles en caliente. En **modo demo** las actualizaciones están desactivadas.
- El actualizador y el instalador no están firmados: el SHA-256 detecta corrupción, pero no sustituye a la firma Authenticode. El detalle técnico y el contrato están en [ACTUALIZACIONES.md](ACTUALIZACIONES.md).

### Brillo y sonido

La pantalla **Brillo y sonido** (también accesible con `Ctrl+9` o desde el menú de la bandeja) reúne el brillo de la pantalla, el volumen de la salida de audio predeterminada y los indicadores OSD.

#### Brillo

- El deslizador y los botones **− 10 %** / **+ 10 %** cambian el brillo del panel interno en pasos del 5 % en el deslizador y del 10 % en los botones. El valor se muestra en grande y el control indica si se usa WMI de pantalla o el brillo del plan de energía activo.
- La vía principal es la interfaz WMI estándar (`WmiMonitorBrightness` / `WmiMonitorBrightnessMethods`). Si el equipo no la expone, la app usa el ajuste de brillo del plan de energía de Windows, que es la vía que empleaba el OSD original de GIGABYTE.
- Las teclas Fn de brillo del teclado del portátil se reciben como informes HID propietarios (`04 00 00 7D` para bajar y `04 00 00 7E` para subir) y cambian el brillo en pasos del 10 % mientras la app esté abierta, también en la bandeja. No es un hotkey estándar de Windows.
- No ejecutes a la vez ControlCenter ni su `OSDwindow.exe`: ambos atenderían las mismas teclas de brillo y podrían aplicar el cambio dos veces.

#### Volumen y silencio

- El deslizador y los botones **− 5 %** / **+ 5 %** controlan el volumen de la salida de audio predeterminada mediante Core Audio (`IAudioEndpointVolume`). **Silenciar** / **Quitar silencio** cambia el estado de silencio.
- Si ajustas el volumen mientras está silenciado, la app quita el silencio. El valor grande muestra el porcentaje o **Silenciado**.
- Las teclas de volumen y silencio de Windows siguen siendo gestionadas por Windows. La app se suscribe a las notificaciones de Core Audio y muestra el indicador también cuando el volumen cambia desde el teclado, la bandeja de Windows u otra aplicación.
- La app no cambia el dispositivo de salida ni la salida de audio de un juego; solo el volumen y el silencio del endpoint predeterminado.

#### Indicadores OSD

- Al cambiar el brillo o el volumen aparece arriba en el centro una tarjeta temporal con icono, nombre, porcentaje y barra. Se oculta a los 1,4 s, no aparece en la barra de tareas, no es una ventana permanente y no activa ni roba el foco a la ventana que estés usando.
- **Probar indicador de brillo** y **Probar indicador de volumen** muestran el OSD sin cambiar el brillo ni el volumen. Funcionan también en modo demo.
- En modo demo los deslizadores, botones y teclas no modifican el equipo. Si un control no está disponible en el equipo, la tarjeta lo indica y el control correspondiente queda deshabilitado.
- El OSD puede tapar una pequeña zona de la pantalla durante 1,4 s. No se muestra sobre juegos en pantalla completa exclusiva si Windows no permite ventanas superpuestas en ese modo.

## 5. Seguridad y buenas prácticas

- Empieza siempre con Normal y valida Manual al 50 % antes de usar velocidades altas.
- Usa el máximo temporal (Fn+F1 o bandeja) solo como refuerzo puntual; no lo dejes activo de forma permanente. Se cancela al salir de la app, al elegir otro perfil o al vencer su temporizador.
- No uses el modo Manual con velocidades bajas bajo carga intensa. La app fuerza el guardián si se activa, pero la refrigeración mecánica y el firmware siguen siendo la última línea de protección.
- El test térmico es una carga intensiva de CPU. No lo uses si sospechas que la refrigeración está averiada, con el portátil sobre una superficie blanda o con la tapa cerrada.
- La calibración de curva también es una carga intensiva de CPU por fases. Mantén el portátil ventilado y con la alimentación conectada; el botón **Normal** de la cabecera detiene la calibración y vuelve a Normal de inmediato.
- La app no genera carga de GPU propia. Para incluir el calor de la GPU, abre tu juego o un benchmark de GPU durante la calibración; si el portátil ya está caliente, deja que se enfríe antes de repetirla.
- Si notas olor, apagado térmico, ruido anormal o temperaturas que suben sin control, pulsa Normal y apaga el equipo.
- Cerrar la ventana con **Mantener en bandeja al cerrar** activado **no restaura Normal**: la app sigue en ejecución. Usa **Salir (restaurar Normal)** en el menú de la bandeja para terminar de verdad. Si hay un test térmico o una calibración activos, se cancelan al ocultar la ventana.
- Si la app se cierra de forma forzada (Administrador de tareas, corte de luz, cuelgue) mientras está en Manual, Turbo o Auto limitado, el firmware puede conservar ese estado. Vuelve a abrir la app (aplica Normal al iniciar) o reinicia el portátil.
- No ejecutes ControlCenter ni otro programa de control de ventiladores al mismo tiempo.
- No uses la opción “Restaurar Normal al cerrar” desactivada salvo que sepas exactamente qué velocidad queda fijada.
- La app no permite el 0 % ni velocidades por debajo del 30 %.
- El HUD es una ventana siempre encima: puede tapar contenido de otras aplicaciones. Ocúltalo con su **×**, con el menú de la bandeja o desde **Sistema** si te molesta.
- El OSD de brillo y volumen es también una ventana temporal siempre encima (1,4 s) y no roba el foco. No ejecutes a la vez ControlCenter ni su `OSDwindow.exe`: ambos atenderían las mismas teclas de brillo y podrían aplicar el cambio dos veces.
- El inicio con Windows crea una tarea programada con privilegios altos. Guarda la carpeta de la app en una ubicación que solo puedan modificar los administradores (por ejemplo, `C:\Program Files\Aorus15GThermal`); si está en una carpeta de usuario, cualquier proceso de ese usuario podría modificarla y la tarea la ejecutaría elevada al iniciar sesión. La app avisa en ese caso.
- El registro térmico continuo ocupa espacio en disco (varias muestras por minuto). Borra los CSV antiguos que no necesites; la app no los elimina automáticamente.
- Las actualizaciones se instalan solo con confirmación y solo en una copia instalada. Si un test térmico o una calibración están activos, detenlos antes; la app no ofrece instalar en ese estado. Un fallo de la comprobación de actualizaciones no cambia el perfil térmico.
- El instalador, el ejecutable y el ayudante no están firmados. Si SmartScreen avisa, comprueba el SHA-256 del activo publicado en la release antes de continuar. El SHA-256 del manifiesto no protege frente a un compromiso de la cuenta del repositorio.

## 6. Archivos y privacidad

| Elemento | Ruta |
|---|---|
| Ejecutable | La carpeta donde descomprimas el ZIP |
| Ajustes | `%ProgramData%\Aorus15GThermal\settings.json` |
| Registro | `%ProgramData%\Aorus15GThermal\logs\aorus15g-thermal.log` |
| Ajustes del modo demo | `%ProgramData%\Aorus15GThermal-Demo\...` |
| CSV del test | La ruta que elijas al exportar |
| Registro térmico continuo | `%ProgramData%\Aorus15GThermal\logs\thermal-YYYYMMDD.csv` |
| Tarea de inicio con Windows | `Aorus15GThermal` en el Programador de tareas |
| Ayudante de actualización | `%ProgramData%\Aorus15GThermal\Updates\Aorus15GThermal.Updater.exe` |
| Instalador descargado | `%ProgramData%\Aorus15GThermal\Updates\<versión>\Aorus15GThermal-Setup-<versión>.exe` (se borra al completar la instalación) |
| Registro del actualizador | `%ProgramData%\Aorus15GThermal\logs\updater.log` e `install-<versión>.log` |

La app se conecta a Internet únicamente para consultar y descargar actualizaciones de GitHub. No envía telemetría, credenciales, registros térmicos ni datos del equipo. El informe de diagnóstico y el CSV se generan y se guardan solo cuando tú lo pides. El CSV incluye temperaturas, RPM, frecuencia y carga de CPU, pero no nombre de usuario ni datos del equipo. El brillo se lee y escribe en el panel mediante WMI o el plan de energía, y el volumen y el silencio en la salida de audio predeterminada mediante Core Audio; la app no graba audio ni guarda esos valores en `settings.json` ni los envía a ningún sitio.

## 7. Modo demo

```powershell
.\Aorus15GThermal.exe --demo
```

El modo demo usa firmware y sensores simulados y no escribe nada en el hardware. Es útil para revisar la interfaz o grabar una demostración. La cabecera y la tarjeta de ventilación muestran **SIMULACIÓN**. Los perfiles automáticos usan estado simulado (corriente y sin juego en primer plano).

El HUD y el registro térmico continuo funcionan en modo demo con los datos simulados. El inicio con Windows, el enlace con el modo de energía de Windows, las actualizaciones y los controles reales de brillo y volumen están deshabilitados en demo para no modificar el equipo; los botones **Probar indicador** del OSD sí funcionan. También puedes lanzar la app con `--tray` para que arranque directamente en la bandeja.

La variante `--demo-hot` (solo para pruebas de desarrollo) simula picos de temperatura para comprobar el guardián.

## 8. Resolución de problemas

| Síntoma | Causa probable | Qué hacer |
|---|---|---|
| “WMI no disponible” en la cabecera | El firmware no expone `GB_WMIACPI_Set/Get`, falta elevación o la BIOS personalizada las eliminó. | Ejecuta la app como administrador. Abre Diagnóstico y exporta el informe. Ejecuta `Diagnostico-WMI.ps1` como administrador. |
| WMI conectado, pero no aparecen temperaturas | Los getters no existen o devuelven valores no válidos. | La app intentará NVAPI/LHM/ACPI. Revisa el diagnóstico. |
| WMI conectado, sin RPM | `getRpm1/2` ausentes o valores fuera de 0–12000. | Solo afecta a la cifra mostrada; el control puede seguir funcionando. Exporta el informe. |
| No aparecen temperaturas tras unos segundos | LibreHardwareMonitor no puede cargar su respaldo (antivirus, permisos, modelo no soportado). | Comprueba que ejecutas como administrador; añade excepción solo si confías en el binario. Revisa “Respaldo LibreHardwareMonitor” en Diagnóstico. |
| Los ventiladores no cambian con Manual | El firmware rechaza las llamadas o el perfil no se aplicó. | Mira el aviso y el registro. Si el mensaje dice que se restauró Normal, el cambio no llegó al firmware. No insistas con Turbo. |
| La app no arranca tras suspender/reanudar | La conexión WMI puede quedar obsoleta. | La app reintenta; abre Diagnóstico y pulsa Actualizar. Si persiste, cierra y vuelve a abrir. |
| SmartScreen bloquea el ejecutable | El binario no está firmado. | Verifica el SHA-256 publicado; si coincide y confías en el origen, usa “Ejecutar de todas formas”. |
| La app se cierra mientras está en Manual | No se restauró Normal. | Vuelve a abrirla; el arranque aplica Normal. Si no arranca, reinicia el portátil. |
| Cierro la ventana y la app sigue en la bandeja | Es el comportamiento con “Mantener en bandeja al cerrar” activado. | Es lo esperado: sigue controlando los ventiladores. Para salir de verdad, usa **Salir (restaurar Normal)** en el menú del icono. Si no quieres este comportamiento, desactívalo en **Automatizar**. |
| El test térmico no arranca | Hay un máximo temporal de Fn+F1 o un cambio de perfil en curso, o el test ya está activo. | Cancela el máximo temporal, espera a que termine la operación y vuelve a pulsar Iniciar. El test no se inicia si el guardián está forzando el 100 % o si hay otra operación pendiente. |
| La automatización no cambia al abrir un juego | El proceso en primer plano no coincide con el `.exe` de la regla (launcher, ventana en otro monitor, juego minimizado) o los perfiles automáticos están desactivados. | Añade el `.exe` real que aparece como ventana activa, comprueba que la automatización está activada y que no hay guardián/Fn+F1/test activos. |
| El test no detecta limitación | No se pudo leer la frecuencia o la CPU no alcanzó 90 °C con caída sostenida. | Es orientativo. Mira “Frecuencia” en el resultado y la nota del test; en equipos donde Windows no expone la frecuencia aparecerá “no determinada”. |
| El máximo temporal no se restaura solo | La duración está en “Hasta pulsar Fn+F1 otra vez”, o el temporizador no se activó. | La duración se elige en **Automatizar**. Con 5/10/15/30 minutos la cabecera muestra cuenta atrás y el perfil se restaura al vencer. |
| El CSV se abre con columnas raras | Excel regional usa `;` o `,` según la configuración. | El CSV usa `;` y BOM UTF-8. Ábrelo con “Datos → Desde texto/CSV” e indica el separador `;` si Excel no lo detecta. |
| La calibración no arranca | No hay temperatura fiable, WMI no está disponible, hay un máximo temporal/test en curso, la calibración ya está activa o el objetivo está a menos de 3 °C del umbral del guardián. | Espera a que haya lecturas; cancela Fn+F1 o el test; espera a que se libere el guardián; sube el objetivo o baja el umbral del guardián (y vuelve a probar). |
| La calibración se detiene por temperatura | El objetivo es demasiado bajo para la refrigeración disponible, el portátil está sobre una superficie blanda, la temperatura ambiente es alta o falta ventilación. | Ventila el portátil, conecta la alimentación y reintenta con un objetivo más alto (por ejemplo 85 °C) y fases más largas (45 o 60 s). Si sigue igual, revisa la refrigeración con el test térmico y exporta el diagnóstico. |
| La curva no tiene en cuenta la GPU | La GPU no estaba bajo carga durante el benchmark o no se pudo leer su temperatura. | Abre tu juego o un benchmark de GPU y déjalo en marcha durante la calibración. Comprueba que “GPU ahora” muestra temperatura; si no, revisa NVAPI/LibreHardwareMonitor en Diagnóstico. |
| La curva resultante es más agresiva de lo que esperaba | El objetivo es bajo, la GPU estaba caliente o el algoritmo no llegó a bajar la velocidad antes de cerrar la fase. | Prueba un objetivo más alto y/o fases de 45–60 s; repite la calibración con la carga que uses de verdad. Puedes editar la curva a mano o pulsar **Restaurar curva anterior**. |
| El HUD no aparece | No está activado, se ocultó con su **×** o el juego está en pantalla completa exclusiva y tapa las ventanas superpuestas. | Actívalo en **Sistema** o en el menú de la bandeja. Prueba el juego en ventana sin bordes si quieres ver el HUD encima. |
| El registro térmico no crece | Está desactivado, no hay lecturas, la carpeta no es escribible o el CSV está bloqueado por otro programa. | Actívalo en **Sistema** y mira el estado y el último error que muestra la tarjeta; libera el archivo o elige otra carpeta de registros. |
| El inicio con Windows no arranca la app | La tarea no se creó, se movió el ejecutable, se desactivó la tarea o el inicio de sesión aún no ha ocurrido. | Activa de nuevo la opción desde este ejecutable (la app recrea la tarea) y comprueba en el Programador de tareas que `Aorus15GThermal` apunta a la ruta actual y está habilitada. |
| El modo de energía de Windows no cambia | El enlace está desactivado, la API de overlay no está disponible o el enlace no pudo aplicarse. | Activa el enlace en **Sistema** y mira el modo actual y el registro. Al desactivarlo o cerrar la app se restaura el modo original. |
| No aparece ninguna actualización nueva | La app ya está en la última versión estable, la comprobación automática está desactivada o no hay conexión con GitHub. | Pulsa **Buscar actualizaciones** en **Sistema → Actualizaciones** y mira el estado. La 1.6.0 estará al día hasta que se publique una versión estable posterior. |
| No deja instalar la actualización | La copia es portátil, no está instalada en una carpeta administrada, hay un test o calibración activos o el instalador ya no está verificado. | Instala con el instalador, detén el test/calibración y vuelve a **Buscar actualizaciones**. En una copia portátil usa **Ver release** y ejecuta el instalador nuevo. |
| La actualización falla o no se reinicia la app | El SHA-256 no coincide, se canceló el UAC, faltaba el ayudante o el instalador devolvió un error. | El ayudante intenta reabrir la versión anterior. Revisa `%ProgramData%\Aorus15GThermal\logs\updater.log` e `install-<versión>.log`; si hace falta, instala manualmente desde la release. |

### Diagnóstico WMI independiente

`Diagnostico-WMI.ps1` es un script de solo lectura. No llama a ningún método `Set`. Como administrador:

```powershell
powershell -ExecutionPolicy Bypass -File .\Diagnostico-WMI.ps1
```

Genera un TXT en el Escritorio. Si las clases no aparecen, el problema está en el firmware o en la exposición ACPI, no en la app.

## 9. Atajos de teclado

- `Fn+F1`: máximo temporal (100 %). Segunda pulsación: restaura el perfil anterior. Si hay temporizador configurado, se restaura solo al vencer.
- `Ctrl+1`: Resumen térmico
- `Ctrl+2`: Control de ventiladores
- `Ctrl+3`: Mi curva
- `Ctrl+4`: Calibrar curva
- `Ctrl+5`: Automatizar
- `Ctrl+6`: Test térmico
- `Ctrl+7`: Diagnóstico
- `Ctrl+8`: Sistema
- `Ctrl+9`: Brillo y sonido

En los teclados con teclado numérico también funcionan `Ctrl+1`…`Ctrl+9` del bloque numérico. Las teclas Fn de brillo del portátil se atienden mediante el informe HID propietario (ver Brillo y sonido).

## 10. Qué no hace esta aplicación

- No controla RGB, batería, límites de carga ni overclocking. Sí cambia el brillo del panel y el volumen y silencio de la salida de audio predeterminada (Brillo y sonido); no cambia el dispositivo de salida ni la salida de audio de un juego. El modo de energía de Windows solo se enlaza de forma opcional y no cambia los límites de potencia ni el boost del procesador.
- No actualiza ni modifica BIOS o EC.
- No accede directamente a los registros del EC ni al SMBus.
- No sustituye los límites térmicos del firmware: el guardián es una capa adicional.
- La detección de juegos es por nombre de ejecutable en primer plano; no lee procesos en segundo plano ni integra APIs de juegos.
- No genera carga de GPU propia; la calibración con calor de GPU usa la carga de tu juego o benchmark.
- La calibración de curva es una búsqueda empírica: no mide vatios ni hace overclocking/undervolting, y sus puntos son aproximados.
- No es un servicio de Windows: los perfiles automáticos, la calibración y el registro térmico solo funcionan mientras la app está abierta, aunque esté en la bandeja. El inicio con Windows sirve para que arranque al iniciar sesión.
- No rota ni borra los CSV del registro térmico y no los envía a ninguna parte.
- No actualiza en caliente una copia portátil ni instala una actualización sin tu confirmación. La actualización automática necesita una copia instalada y una release estable más nueva que la versión en uso.
