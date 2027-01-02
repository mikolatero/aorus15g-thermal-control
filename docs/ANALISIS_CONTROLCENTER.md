# Análisis de ControlCenter 25.11.12.01 y del acceso a hardware del AORUS 15G YC

## Resumen ejecutivo

El instalador aportado es un paquete NSIS autocontenido de **ControlCenter 25.11.12.01** para Windows 10/11 DCHU. La lógica de ventiladores está en el ensamblado .NET **`DeepFan.dll`**, que invoca las clases ACPI-WMI **`GB_WMIACPI_Get`** y **`GB_WMIACPI_Set`** del espacio `root\WMI`. No se encontró que la ruta de control de ventiladores escriba directamente en los registros del EC; las escrituras directas al EC son otra técnica usada por herramientas comunitarias de Linux y no se han empleado aquí.

La aplicación nueva reproduce las recetas WMI relevantes, aplica límites de seguridad y añade una curva de temperatura propia en espacio de usuario. No carga ni redistribuye binarios de ControlCenter.

El atajo **Fn+F1** tampoco es una orden directa del EC: el teclado envía un informe HID propietario y es la aplicación quien lo escucha y ordena el 100 %. La nueva aplicación implementa ese mismo canal con raw input de Windows; el detalle está en la sección 3.6. El **brillo y el volumen** siguen el mismo patrón: las teclas de brillo llegan como informes HID propietarios y las de volumen las gestiona Windows; el OSD original es un ejecutable aparte que solo muestra el indicador (sección 3.7).

## 1. Muestras analizadas

| Archivo | SHA-256 |
|---|---|
| `ControlCenter_Ver_25.11.12.01.exe` | `FE4BDDF2614BCBA1B15120F91ADDEE2BE9081672E8067143E6CB1790FDBE3ACB` |
| `nb-driver-64bit-win10-win11-dchu-controlcenter-25.11.12.01.zip` | `28271A3E49C7C0D89A7EDF4ACACEA2C02E23D8BA8DD8A5444E84E6D9E520A6D0` |
| `AORUS_15G_YXKVC_BIOS_FB07_EC_001_WIN10.exe` | `875E3290004871A0705BF853E3E746ACFC6A50FF056E6D1A2C31DB8DF4D84FF5` |
| `nb-bios-aorus15g-vc-win10-64bit-fb07-ec-f001.zip` | `825E5C624B8086F9A6B5ECC9D97633CE6829E5064051C8D270953F33ABE81ED7` |

Los dos ZIP contienen exactamente un ejecutable cada uno, idéntico por SHA-256 al que está suelto en la carpeta. No aportan una carpeta ya extraída.

El ejecutable de ControlCenter es un PE de 32 bits con cabecera NSIS-Park-3 Unicode. El paquete se extrajo con 7-Zip 26.07 en `analysis\cc_installer` sin ejecutarlo. El ejecutable de BIOS es un SFX 7z con `info.xml` y `X5LQVCFB07.rom` (16 MiB).

## 2. Qué contiene ControlCenter

Los ensamblados principales están compilados para .NET Framework 4 (`ControlCenter`, `DeepFan`, `MainSkin`, `SmartDashboard`, `SmartManager`, `SmartUpdate`, `FusionKeyboard`, `Aorus15Keyboard`, `CPUOC`, `AiBoost`, `ProfileHelperModel`, etc.). La versión interna de `DeepFan`, `MainSkin`, `SmartDashboard` y `ControlCenter` es `24.12.24.1`; los archivos tienen fecha de noviembre de 2025.

Mapa funcional reconstructido a partir de los archivos y del código descompilado:

| Área | Componentes | Función |
|---|---|---|
| Interfaz y piel | `MainSkin.dll`, `ControlCenter.exe`, `ControlCenter` | Ventana WPF, navegación, recursos visuales, perfiles de usuario. |
| Ventiladores | `DeepFan.dll` | Perfiles Normal/Silencioso/Gaming/Turbo, control fijo, auto limitado, curva de 15 puntos, RPM y avisos. |
| Sensores/panel | `SmartDashboard.dll` | Temperaturas/uso de GPU por NVAPI, uso de CPU/RAM, discos, red, batería, salud de ventiladores. |
| Energía y overclocking | `CPUOC.dll`, `AiBoost.dll`, `IntelOverclockingSDK.dll`, `XtuCommon.dll`, `NvFunc.dll` | Límites/overclock de CPU, boost de GPU, perfiles de energía. |
| Teclado RGB | `FusionKeyboard.dll`, `Aorus15Keyboard.dll`, `CoreX11/12/14/18.dll` | Efectos y matriz RGB, teclado Fusion. |
| Batería y carga | `SmartManager.dll` | Límites de carga, modos de energía, Dynamic Boost/AI Boost, información de batería. |
| Actualización | `SmartUpdate.dll`, `CloudMatrixControlCenter.exe`, `HomeCloud` | Comprobación de actualizaciones y servicios cloud. |
| Otros | perfiles ICC en `color\`, `NahimicAPI.dll`, `KillerSDK_ASDControl.dll`, `OSD\...`, `XTUSetup.exe`, redistribuibles VC++ | Calibración de pantalla, audio, red Killer, OSD, instaladores de terceros. |

No todas esas funciones aplican al AORUS 15G YC; el paquete es multi-modelo. Para el objetivo pedido (temperatura y ventiladores) las piezas relevantes son `DeepFan.dll` y los métodos WMI que invoca.

## 3. Lógica de ventiladores en DeepFan

`DeepFan.dll` contiene `testUsercontrolDll.DeepFan`, `Helpers`, `CPOWERAPI`, una interfaz WPF y recursos para varios idiomas. Los puntos de entrada de hardware están en `testUsercontrolDll.Helpers`.

### 3.1 Clases WMI

Todas las operaciones de ventilador se hacen contra:

```text
root\WMI : GB_WMIACPI_Get
root\WMI : GB_WMIACPI_Set
```

`Helpers` abre `ManagementScope("root\\WMI")` con `EnablePrivileges = true` e `ImpersonationLevel.Impersonate`, obtiene una instancia de la clase y llama a `InvokeMethod`.

### 3.2 Secuencias observadas en el original

Las siguientes secuencias están sacadas de `DeepFan.xaml.cs` (arranque, clic de perfiles y `applyFANprofile`) y de `Helpers.cs`:

| Perfil original | Llamadas `GB_WMIACPI_Set` (en orden) |
|---|---|
| Normal (`smartfan == 1`) | `SetFixedFanStatus(0)`, `SetStepFanStatus(0)`, `SetAutoFanStatus(0)`, `SetNvThermalTarget(0)` |
| Silencioso (`smartfan == 0`) | `SetFixedFanStatus(0)`, `SetStepFanStatus(0)`, `SetAutoFanStatus(0)`, `SetNvThermalTarget(1)` |
| Gaming (`smartfan == 2`) | `SetFixedFanStatus(0)`, `SetStepFanStatus(0)`, `SetAutoFanStatus(1)`, `SetNvThermalTarget(0)` |
| Turbo / ventilador al máximo | `SetAutoFanStatus(0)`, `SetFixedFanStatus(0)`, `SetStepFanStatus(1)`, `SetFixedFanStatus(1)`, `SetFixedFanSpeed(229)`, `SetGPUFanDuty(229)` |
| Manual / fijo | `SetAutoFanStatus(0)`, `SetFixedFanStatus(0)`, `SetStepFanStatus(1)`, `SetFixedFanStatus(1)`, `SetFixedFanSpeed(raw)`, `SetGPUFanDuty(raw)` |
| Auto limitado | `SetAutoFanStatus(0)`, `SetFixedFanStatus(0)`, `SetStepFanStatus(1)`, `SetFanAdjustStatus(raw)` |

Notas:

- El original también intercala `SetCurrentFanStep(0)` y, en algunos modelos, `SetSuperQuiet` o llamadas de whisper de NVIDIA. La aplicación nueva no usa esos métodos opcionales; las recetas de la tabla son las que emplea el reemplazo abierto específico para 15G YC y las que el firmware del 15G acepta según esa fuente.
- `SetNvThermalTarget` y `SetGPUFanDuty` se tratan como **opcionales**. Si el firmware no los expone, el perfil se aplica igualmente y queda constancia en el registro.
- `SetFanAdjustStatus` para Auto limitado no aparece como perfil independiente en el fragmento de `DeepFan` estudiado; la receta usada aquí procede del reemplazo abierto del 15G YC (ver fuentes externas).
- El firmware puede exponer varias instancias de la clase WMI. La nueva aplicación prueba todas las instancias y, por último, la invocación a nivel de clase.

### 3.3 Conversión de porcentaje a byte de velocidad

El original almacena/usa el byte de velocidad como:

```text
raw = (byte)(229 * porcentaje / 100)     // truncamiento entero
```

La interfaz original mueve el porcentaje en pasos de 5 entre 30 y 100. La tabla resultante es:

| % | 30 | 35 | 40 | 45 | 50 | 55 | 60 | 65 | 70 | 75 | 80 | 85 | 90 | 95 | 100 |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| byte | 68 | 80 | 91 | 103 | 114 | 125 | 137 | 148 | 160 | 171 | 183 | 194 | 206 | 217 | 229 |

La nueva aplicación aplica exactamente este mapeo y redondea cualquier porcentaje de entrada al paso de 5 más cercano, con suelo del 30 %.

### 3.4 Curva de 15 puntos del original

`DeepFan` incluye una tabla de 15 puntos (temperatura, duty) que se carga en el registro `CustomFanTable` y se envía con `SetFanIndexValue(Index, Temperture, Value)` tras activar el modo escalonado. Para la rama que incluye `yc` (AORUS 15G YC), los valores por defecto son:

```text
(0,25) (50,30) (53,35) (56,40) (59,45) (62,50) (65,55) (68,60)
(71,65) (74,70) (77,75) (80,80) (83,85) (86,90) (89,100)
```

El byte de cada punto también es `229 * duty / 100`. El original escribe la tabla en el EC a través de WMI y deja que el firmware gestione la curva.

La aplicación nueva **no usa `SetFanIndexValue` ni persiste una tabla en el firmware**. Implementa una curva propia de 2–8 puntos en espacio de usuario y cambia la velocidad fija cada 1 s mediante `SetFixedFanSpeed`/`SetGPUFanDuty`. Ventajas: el usuario ve inmediatamente el porcentaje efectivo, puede cambiar la curva sin reescribir el EC y la aplicación puede aplicar histéresis y un guardián independiente. Inconveniente: si la app se cierra de forma forzada, la curva deja de actualizarse y el firmware conserva la última velocidad fija; por eso el arranque siempre aplica Normal y el cierre normal restaura Normal.

### 3.5 Lecturas

`GB_WMIACPI_Get` se usa en `SmartDashboard` y en la biblioteca de monitorización. Los getters relevantes son:

| Método | Salida | Uso |
|---|---|---|
| `getCpuTemp` | `Data` uint16 | Temperatura de CPU en °C. |
| `getGpuTemp1`, `getGpuTemp2` | `Data` uint16 | Temperaturas de GPU en °C; se prueban en ese orden. |
| `getRpm1`, `getRpm2` | `Data` uint16 | RPM de los ventiladores 1 y 2 (CPU/GPU). |
| `GetFanHealth` | `Data` uint8 | Salud del ventilador (no usada para controlar). |

Sobre los RPM hay una discrepancia que conviene documentar: el código WPF de `SmartDashboard.getFanSpeed` reordena los dos bytes del valor `Data`; en cambio, el proyecto abierto específico del 15G YC y plugins públicos de FanControl para portátiles Gigabyte muestran `Data` directamente y lo validan en el rango 0–12000. La nueva aplicación usa `Data` directamente y descarta valores fuera de rango. El control de los ventiladores no depende de esta lectura; si en el 15G YC físico los RPM se vieran mal, solo afectaría a la cifra mostrada.

### 3.6 Fn+F1: no es un hotkey de Windows, es raw input HID de la app

En `ControlCenter.exe` (`SoftwareCenter.MainWindow`) no hay un `RegisterHotKey` para F1. El manejador de mensajes de la ventana WPF (`HwndSourceHook`) atiende `WM_INPUT` (255) y registra dispositivos HID con la página de uso propietaria **`0xFF02`** y uso **1**:

```text
UsagePage = 0xFF02 (65282)   Usage = 1
Flags = INPUTSINK (y DEVNOTIFY en algunas variantes)
```

El manejador recibe el `RAWINPUT` como **`RIM_TYPEHID` (dwType = 2)**, no como teclado estándar. El código original lee el bloque de datos con la estructura de un teclado, pero en realidad está reinterpretando el encabezado de un `RAWHID`:

| Campo leído por ControlCenter | Significado real en `RAWHID` | Valor para Fn+F1 |
|---|---|---|
| `Makecode` (ushort) | parte baja de `dwSizeHid` | 4 |
| `Flags` (ushort) | parte alta de `dwSizeHid` | 0 |
| `Reserved` / `VKey` | `dwCount` | 0 / 0 |
| `Message` (uint) | primeros 4 bytes de `bRawData` | `0x84000004` little-endian |

Es decir, el teclado envía un informe HID de **4 bytes: `04 00 00 84`**. Al recibirlo, `ControlCenter`:

1. Lee y escribe `FanHotKey` en su clave de registro para recordar si el máximo temporal está activo.
2. Llama a `DeepFan.HandleFanHotKey(bHotKey, btoggle)`.
3. La primera pulsación aplica `SetFixedFanSpeed(229)` y `SetGPUFanDuty(229)` (100 %) y guarda el perfil que estaba seleccionado (`SmartFan`).
4. La segunda pulsación vuelve a aplicar el perfil guardado: Normal, Silencioso, Gaming, Manual fijo, Auto limitado, etc.

Por tanto, **el cambio de ventiladores lo hace la aplicación, no el EC por sí solo**. El firmware del teclado solo genera el informe HID; sin ControlCenter (o sin esta app escuchando) la tecla no tiene ese efecto sobre los ventiladores. Es un atajo dependiente de la app mientras está abierta, no un atajo global del sistema operativo.

La aplicación nueva implementa el mismo canal en `FnF1Hotkey.cs`:

- Registra `UsagePage = 0xFF02`, `Usage = 1` con `RIDEV_INPUTSINK` sobre la ventana principal, por lo que recibe el informe aunque la ventana no esté en primer plano (no hace falta bandeja del sistema).
- Comprueba `RIM_TYPEHID`, `dwSizeHid == 4`, `dwCount >= 1` y los bytes `04 00 00 84`.
- Aplica un antirrebote de 600 ms para no invertir el estado dos veces si llegan varios mensajes por una pulsación.
- Primera pulsación: 100 % temporal, sin modificar los ajustes guardados. La curva y el guardián se pausan mientras el máximo temporal esté activo.
- Segunda pulsación: restaura el perfil anterior. Si era **Mi curva**, recalcula el objetivo con la temperatura actual; si no hay temperatura fiable, restaura Normal. Si era Manual o Auto limitado, usa el porcentaje guardado.
- Si el guardián ya está activo o el perfil es Turbo, Fn+F1 no duplica la orden (no hay nada que cambiar).
- Al elegir otro perfil en la interfaz o al cerrar la app, el máximo temporal se cancela. Al cerrar se restaura Normal incluso si el usuario había desactivado “Restaurar Normal al cerrar”.

Limitación de verificación: el patrón del informe y el registro raw input se han comprobado en el código original y con pruebas unitarias; la recepción del informe real desde el teclado del 15G YC solo puede confirmarse en ese portátil.

### 3.7 Brillo, volumen y OSD

El paquete de ControlCenter incluye `OSD\OSDwindow.exe` y una biblioteca de Core Audio (`CoreAudioApi.dll`). Del análisis de esos componentes y de los informes del teclado se deduce:

- **Brillo**: el teclado propietario envía los mismos informes HID de 4 bytes que Fn+F1: `04 00 00 7D` para bajar y `04 00 00 7E` para subir. ControlCenter los atiende y aplica el cambio de brillo a través de `CPOWERAPI` (el ajuste de brillo del plan de energía activo). El brillo también es accesible por la clase WMI estándar de Windows `WmiMonitorBrightness` / `WmiMonitorBrightnessMethods`.
- **Volumen**: las teclas de volumen y silencio del teclado las gestiona Windows; ControlCenter se limita a mostrar su indicador. El volumen y el silencio del endpoint de reproducción predeterminado se leen y escriben con Core Audio (`IAudioEndpointVolume`), y `OSDwindow.exe` muestra el OSD cuando Windows notifica el cambio.
- **OSD**: es un proceso aparte (`OSDwindow.exe`), no una ventana del proceso principal. Muestra el indicador temporal y se oculta solo.

La aplicación nueva **no redistribuye ni ejecuta** `OSDwindow.exe`, `CoreAudioApi.dll` ni ningún otro binario de GIGABYTE. Implementa lo necesario con APIs de Windows y código propio:

- `DisplayBrightnessService.cs`: intenta primero WMI (`WmiMonitorBrightness`/`WmiMonitorBrightnessMethods`); si el firmware no la expone, cae al brillo del plan de energía activo con `powrprof` (`PowerReadACValueIndex`, `PowerWriteACValueIndex`, `PowerSetActiveScheme`), igual que el original.
- `AudioVolumeService.cs`: interfaces COM de Core Audio (`IMMDeviceEnumerator`, `IMMDevice`, `IAudioEndpointVolume` y `IAudioEndpointVolumeCallback`) definidas en código propio, sin DLL de terceros. Las notificaciones permiten mostrar el OSD también cuando el volumen cambia desde el teclado, la bandeja de Windows u otra aplicación.
- `OsdForm.cs`: OSD propio (ventana WinForms sin activación, sin barra de tareas, siempre encima, se oculta a los 1,4 s) con iconos y barras dibujados por código.
- `FnF1Hotkey.cs`: amplía la clasificación del raw input propietario para distinguir Fn+F1 (`04 00 00 84`), brillo abajo (`04 00 00 7D`) y brillo arriba (`04 00 00 7E`); los informes de volumen del vendor se ignoran porque ya los gestiona Windows.

El brillo WMI y el del plan de energía, el volumen Core Audio y el OSD se probaron en el equipo de desarrollo (con restauración de los valores originales). La recepción de los informes Fn de brillo desde el teclado físico del AORUS 15G YC y el conflicto con `OSDwindow.exe` de ControlCenter quedan pendientes de validación en ese portátil.

## 4. BIOS/EC de referencia

El paquete de BIOS contiene:

- `X5LQVCFB07.rom`: 16 MiB, versión **FB07**, EC **F001**, placa/plataforma `X5LQVC`.
- `AFUWINx64.EXE`, `amifldrv64.sys`, `SmartFlash.exe` y `switchProfile.exe`.

La imagen se extrajo con UEFIExtract 0.42.0. Es un firmware AMI Aptio V con regiones de descriptor, Intel ME y BIOS. No se encontraron en texto plano las cadenas `GB_WMIACPI`, `DSDT` ni `SSDT` en las secciones extraídas: las tablas ACPI que expone el firmware se generan o descomprimen en tiempo de arranque, y el MOF WMI no está como texto trivial en la imagen. Por tanto, la imagen sirvió para confirmar el modelo y la versión de BIOS/EC, pero la semántica de los métodos se obtuvo del decompilado y de fuentes independientes.

No se necesitó modificar la BIOS ni el EC. La app usa los métodos ACPI que el firmware ya expone al sistema. La BIOS personalizada con menús desbloqueados no debería afectar a esta interfaz, siempre que conserve las clases WMI; si no las conserva, el diagnóstico de la app lo indicará claramente.

## 5. Fuentes externas de contraste

Se consultaron y contrastaron las siguientes fuentes públicas. Ninguna de ellas se ha copiado como código en este proyecto; se usaron para confirmar nombres de métodos, secuencias y comportamiento.

1. [Aorus-open-control-center](https://github.com/kneesurgeryfzzling-ui/Aorus-open-control-center): reemplazo abierto declarado específicamente para el AORUS 15G YC. Su README describe perfiles de firmware, curva personalizada, guardián, WMI persistente y el orden de llamadas. Fue la corroboración principal de que las recetas de la tabla funcionan en este modelo. No se encontró un archivo de licencia en ese repositorio, por lo que **no se reutilizó su código**.
2. [lm-sensors, issue #400](https://github.com/lm-sensors/lm-sensors/issues/400): volcado del MOF de `GB_WMIACPI_Get` y `GB_WMIACPI_Set` de un Aero 16 (SKU P86YE5) de la misma familia. Confirma las firmas de `getCpuTemp`, `getGpuTemp1/2`, `getRpm1/2`, `SetFixedFanSpeed`, `SetFanAdjustStatus`, `SetFanIndexValue`, `GetFanHealth`, etc.
3. [FanControl.GigabyteWMI](https://github.com/justin-mecham/FanControl.GigabyteWMI): plugin WMI para portátiles Gigabyte. Confirma el uso de `getCpuTemp`, `getGpuTemp1`, `getRpm1`, `getRpm2` y `Data` como valor directo, y la tabla de 16 niveles de duty.
4. [GBFan-AfterburnerPlugin](https://github.com/Dapi34/GBFan-AfterburnerPlugin): plugin de monitorización que lee `getCpuTemp`, `getGpuTemp1`, `getRpm1` y `getRpm2` de `GB_WMIACPI_Get`.
5. [Artículo sobre control de ventiladores del AORUS 15G](https://www.castoriscausa.com/posts/2022/06/25/aorus15g-fan-control/): documenta los modos y registros del EC usados por herramientas de Linux. Se cita como contexto; la app nueva **no escribe** esos registros.

## 6. Diseño de la aplicación nueva

### 6.1 Arquitectura

```text
Aorus15GThermal.Core      Lógica pura y controlador térmico (sin UI)
  FanMath                 Bytes, curvas, secuencias WMI
  ThermalController       Aplicación de perfiles, guardián, histéresis, cierres seguros

Aorus15GThermal (WinForms)
  WmiFirmware             IFirmware sobre root\WMI; invocación robusta
  NvidiaTempReader        NVAPI en espacio de usuario (sin driver de kernel)
  WindowsSensorFeed       WMI -> NVAPI -> LibreHardwareMonitor -> ACPI
  SettingsStore/FileLog   Configuración y registro
  MainForm + Views        Interfaz en español

tools/                    Diagnóstico WMI, prueba de sensores, tour de UI, preview
tests/                    Pruebas automáticas de la lógica térmica
```

### 6.2 Máquina de estados

- **Arranque**: envía siempre el plan Normal aunque la última sesión terminara en Manual.
- **Aplicación manual/perfil**: solo cambia el estado interno si todas las llamadas esenciales devuelven éxito. Si falla una llamada esencial, intenta restaurar Normal y lo notifica.
- **Curva**: cada 1 s calcula el objetivo con la temperatura máxima válida (CPU/GPU). Si sube, aplica de inmediato. Si baja, espera 4 lecturas consecutivas (≈4 s) antes de bajar.
- **Guardián**: dos lecturas consecutivas por encima del umbral disparan Turbo al 100 %. Para salir exige diez lecturas consecutivas (≈10 s) por debajo de umbral − 8 °C. Turbo no dispara el guardián.
- **Pérdida de sensores**: si la curva no tiene temperatura válida durante 3 lecturas (≈3 s), pasa a Normal y marca la curva como en pausa. Si el guardián pierde la temperatura durante 15 lecturas (≈15 s), pasa a Normal. Cuando vuelven los sensores, la curva se reanuda.
- **Cierre**: restaura Normal por defecto. La opción se puede desactivar en “Mi curva”, pero no es la configuración recomendada.

### 6.3 Límites deliberados

- No se implementa `TurnOffFan`, ni duty 0 %, ni escritura directa al EC.
- No se implementan cambios de BIOS/EC, overclocking, RGB, batería ni perfiles de energía: no son necesarios para el objetivo y aumentan el riesgo.
- No se reutiliza ningún binario, recurso ni interfaz de ControlCenter.

## 7. Nivel de evidencia y pendiente de validar

| Afirmación | Nivel |
|---|---|
| ControlCenter es NSIS y contiene los ensamblados indicados | Verificado directamente en los archivos. |
| DeepFan usa `GB_WMIACPI_*` y las secuencias de la tabla | Verificado por decompilación de `DeepFan.dll`. |
| La conversión de porcentaje a byte es `229 * % / 100` | Verificado en el código original; tabla repetida en fuentes externas. |
| Las recetas de Normal/Manual/Turbo funcionan en 15G YC | Corroborado por proyecto abierto específico del modelo; no ejecutado aún en el 15G YC físico. |
| `getCpuTemp`, `getRpm1/2` existen en el 15G YC | Muy probable por el código de la app de referencia y el MOF de la familia; se comprueba en el diagnóstico de la app. |
| La temperatura GPU por WMI existe en el 15G YC | Dudosa: la app de referencia depende de LHM para GPU. Por eso se añadió NVAPI y LHM como respaldo. |
| Fn+F1 es raw input HID `0xFF02/1` con informe `04 00 00 84` | Verificado en `ControlCenter.exe` descompilado; el registro raw input se comprobó en ejecución. La recepción desde el teclado físico queda pendiente. |
| La app nueva controla ventiladores en el 15G YC | **Pendiente de prueba física**. |

La lista de comprobación para esa prueba está en [VERIFICACION.md](VERIFICACION.md).
