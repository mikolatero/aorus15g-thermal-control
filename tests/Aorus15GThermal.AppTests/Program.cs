using Aorus15GThermal;
using Aorus15GThermal.Core;
using Aorus15GThermal.UI;
using System.Drawing;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Windows.Forms;

namespace Aorus15GThermal.AppTests;

internal static class Program
{
    private static int _passed;
    private static int _failed;

    [STAThread]
    private static int Main()
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        Console.WriteLine("AORUS 15G Thermal Control · pruebas de integración de UI");
        Console.WriteLine("========================================================");
        Run("Fn+F1: patrón HID propietario 04 00 00 84", FnF1Pattern);
        Run("Simulación: perfiles y velocidad simulada", SimulationModes);
        Run("Editor de curva: mover, eliminar, presets y eventos", CurveEditorBehavior);
        Run("Simulación: carga de CPU, GPU y ventilador afectan a la temperatura", SimulationThermalResponse);
        Run("Registro térmico: archivo diario, estadísticas y exportación", ThermalSessionLoggerBehavior);
        Run("Inicio con Windows: consulta de la tarea programada", StartupTaskQuery);
        Run("Energía de Windows: API de modo de energía disponible", PowerModeQuery);
        Run("Actualizador: detecta la copia instalada frente a la portátil", UpdateInstallLayoutDetection);
        Run("Actualizador: consulta simulada, descarga verificada y la reutiliza", UpdateManagerSimulatedFlow);
        Run("Actualizador: una copia portátil no descarga ni instala", UpdateManagerPortableDoesNotDownload);
        Run("Fn: clasifica Fn+F1, brillo y rechaza informes ajenos", VendorHidClassification);
        Run("UI: gauge, métricas y slider invalidan o confirman el valor", QuickUiRefreshes);
        Run("OSD: muestra brillo y volumen sin robar el foco", OsdNoActivation);

        Console.WriteLine();
        Console.WriteLine($"Resultado: {_passed} correctas, {_failed} fallidas.");
        return _failed == 0 ? 0 : 1;
    }

    private static void FnF1Pattern()
    {
        Check(FnF1Hotkey.IsFnF1Report(2, 4, 1, new byte[] { 0x04, 0x00, 0x00, 0x84 }),
            "informe original reconocido");
        Check(!FnF1Hotkey.IsFnF1Report(1, 4, 1, new byte[] { 0x04, 0x00, 0x00, 0x84 }),
            "tipo de raw input incorrecto rechazado");
        Check(!FnF1Hotkey.IsFnF1Report(2, 8, 1, new byte[] { 0x04, 0x00, 0x00, 0x84 }),
            "tamaño HID distinto de 4 rechazado");
        Check(!FnF1Hotkey.IsFnF1Report(2, 4, 0, new byte[] { 0x04, 0x00, 0x00, 0x84 }),
            "cero informes rechazado");
        Check(!FnF1Hotkey.IsFnF1Report(2, 4, 1, new byte[] { 0x04, 0x00, 0x00, 0x00 }),
            "otro informe de 4 bytes rechazado");
        Check(!FnF1Hotkey.IsFnF1Report(2, 4, 1, new byte[] { 0x04, 0x00, 0x00 }),
            "informe corto rechazado");
        Check(FnF1Hotkey.VendorUsagePage == 0xFF02 && FnF1Hotkey.VendorUsage == 0x01,
            "usage page/usage del teclado AORUS");
    }

    private static void SimulationModes()
    {
        foreach (var (mode, percent, expected) in new (FanMode, int, int?)[]
                 {
                     (FanMode.Fixed, 60, 60),
                     (FanMode.CappedAuto, 70, 70),
                     (FanMode.Turbo, 30, 100),
                     (FanMode.Normal, 60, null),
                     (FanMode.Quiet, 60, null),
                     (FanMode.Gaming, 60, null)
                 })
        {
            var state = new SimulationState();
            ApplyPlan(state, mode, percent);
            Equal(expected, state.CommandedPercent, $"simulación {mode}");
        }
    }

    private static void CurveEditorBehavior()
    {
        var editor = new CurveEditor();
        editor.SetPoints(FanMath.DefaultCurve());
        Equal(8, editor.Points.Count, "8 puntos por defecto");
        var events = 0;
        editor.PointsChanged += (_, _) => events++;

        editor.MoveSelected(1, 5);
        var selected = editor.SelectedPoint!;
        Equal(41, selected.Temperature, "temperatura +1");
        Equal(35, selected.Percent, "velocidad limitada por el siguiente punto");
        Equal(1, events, "un evento por movimiento");

        editor.MoveSelected(-100, -100);
        Check(editor.SelectedPoint!.Temperature == FanMath.MinCurveTemp, "temperatura mínima");
        Check(editor.SelectedPoint!.Percent == FanMath.MinPercent, "velocidad mínima");

        while (editor.Points.Count > FanMath.MinCurvePoints)
            Check(editor.RemoveSelected(), "eliminar punto");
        Check(!editor.RemoveSelected(), "no se puede bajar de 2 puntos");
        Equal(2, editor.Points.Count, "quedan 2 puntos");

        editor.SetPreset("Rendimiento");
        Equal(6, editor.Points.Count, "preset Rendimiento");
        Check(events > 6, "los cambios notifican al controlador");
    }

    private static void ThermalSessionLoggerBehavior()
    {
        var directory = Path.Combine(Path.GetTempPath(), "Aorus15GThermalTests-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var logger = new ThermalSessionLogger(directory);
            logger.Enabled = true;
            var state = new ThermalState
            {
                Mode = FanMode.Normal,
                PowerLine = Aorus15GThermal.Core.PowerLineStatus.Ac,
                CommandedPercent = 50,
                GuardEnabled = true,
                GuardThreshold = 93,
                FirmwareAvailable = true
            };
            var frame = new SensorFrame
            {
                CpuTemp = 60,
                GpuTemp = 50,
                Fan1Rpm = 2500,
                Fan2Rpm = 2400,
                CpuLoad = 20,
                CpuCurrentMhz = 3000,
                CpuMaxMhz = 3100,
                Source = "Prueba"
            };
            logger.Append(new SensorSnapshot { Timestamp = new DateTime(2026, 1, 2, 10, 0, 0), Frame = frame }, state);
            logger.Append(new SensorSnapshot { Timestamp = new DateTime(2026, 1, 2, 10, 0, 2), Frame = frame }, state);
            var stats = logger.GetStats();
            Check(stats.Enabled && stats.SampleCount == 2, "dos muestras registradas");
            var path = Path.Combine(directory, "thermal-20260102.csv");
            Check(File.Exists(path), "archivo diario creado");
            Check(stats.AverageCpuC == 60 && stats.PeakCpuC == 60, "estadísticas CPU");
            Check(stats.AverageGpuC == 50 && stats.PeakGpuC == 50, "estadísticas GPU");
            Check(stats.PeakRpm == 2500, "RPM máximo");
            var exportPath = Path.Combine(directory, "export.csv");
            Check(logger.ExportCurrent(exportPath, out var error), "exportación: " + error);
            Check(File.Exists(exportPath), "archivo exportado");
            logger.Close();
            Check(!logger.GetStats().Enabled, "registro cerrado");
            var lines = File.ReadAllLines(path);
            Check(lines.Length == 3, "cabecera y dos filas");
            Check(lines[0].StartsWith("fecha_hora;"), "cabecera CSV");
        }
        finally
        {
            try { Directory.Delete(directory, recursive: true); } catch { }
        }
    }

    private static void StartupTaskQuery()
    {
        var status = WindowsStartupManager.GetStatus();
        Check(status.Supported, "la consulta de tareas programadas debe funcionar: " + status.Detail);
        Check(!string.IsNullOrWhiteSpace(status.Detail), "detalle del estado de inicio con Windows");
    }

    private static void PowerModeQuery()
    {
        var controller = new WindowsPowerModeController();
        Check(controller.IsAvailable, "la API de modo de energía de Windows debe estar disponible");
        Check(controller.GetCurrentMode() != WindowsPowerMode.Unknown, "modo de energía actual reconocido");
    }

    private static void UpdateInstallLayoutDetection()
    {
        var directory = Path.Combine(
            Path.GetTempPath(), "Aorus15GThermalTests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            Check(!UpdateInstallationDetector.IsInstalledLayout(directory),
                "una carpeta sin desinstalador es una copia portátil");
            File.WriteAllText(Path.Combine(directory, "unins000.exe"), "marcador");
            Check(UpdateInstallationDetector.IsInstalledLayout(directory),
                "una carpeta con unins000.exe es una instalación administrada");
            Check(!UpdateInstallationDetector.IsInstalledLayout(
                Path.Combine(directory, "no-existe")), "carpeta inexistente no es instalación");
        }
        finally
        {
            try { Directory.Delete(directory, recursive: true); } catch { }
        }
    }

    private static void UpdateManagerSimulatedFlow()
    {
        var bytes = new byte[120_000];
        new Random(2468).NextBytes(bytes);
        var manifestJson = BuildUpdateManifestJson("2.0.0", bytes);
        var root = Path.Combine(
            Path.GetTempPath(), "Aorus15GThermalUpdates-" + Guid.NewGuid().ToString("N"));
        var log = new FileLog(Path.Combine(root, "aorus.log"));
        Directory.CreateDirectory(root);
        try
        {
            using (var manager = new UpdateManager(
                       log, demo: false, currentVersion: new Version(1, 5, 0),
                       handler: CreateUpdateHandler(manifestJson, bytes, "2.0.0"),
                       updatesRoot: Path.Combine(root, "Updates"), installedCopy: true))
            {
                var check = manager.CheckAsync().GetAwaiter().GetResult();
                Check(check.Attempted, "se intentó la comprobación");
                Equal(UpdatePhase.Available, manager.Status.Phase, "actualización disponible");
                Equal("2.0.0", manager.Status.Manifest?.VersionText, "versión ofrecida");
                Check(manager.Status.CanDownload, "se puede descargar");
                var downloaded = manager.DownloadAsync().GetAwaiter().GetResult();
                Check(downloaded, "descarga completada");
                Equal(UpdatePhase.ReadyToInstall, manager.Status.Phase, "lista para instalar");
                var manifest = manager.Status.Manifest!;
                var installerPath = manager.GetInstallerPath(manifest);
                Check(File.Exists(installerPath), "instalador descargado en la carpeta de trabajo");
                Check(UpdateDownloader.VerifyFileAsync(
                        installerPath, manifest.Installer.Size, manifest.Installer.Sha256)
                    .GetAwaiter().GetResult(), "instalador verificado con su SHA-256");
            }

            using (var again = new UpdateManager(
                       log, demo: false, currentVersion: new Version(1, 5, 0),
                       handler: CreateUpdateHandler(manifestJson, bytes, "2.0.0"),
                       updatesRoot: Path.Combine(root, "Updates"), installedCopy: true))
            {
                var check = again.CheckAsync().GetAwaiter().GetResult();
                Check(check.Attempted, "segunda comprobación");
                Equal(UpdatePhase.ReadyToInstall, again.Status.Phase,
                    "reutiliza el instalador ya descargado y verificado");
            }

            using (var current = new UpdateManager(
                       log, demo: false, currentVersion: new Version(2, 0, 0),
                       handler: CreateUpdateHandler(manifestJson, bytes, "2.0.0"),
                       updatesRoot: Path.Combine(root, "Updates"), installedCopy: true))
            {
                var check = current.CheckAsync().GetAwaiter().GetResult();
                Check(check.Attempted, "comprobación con la versión actual");
                Equal(UpdatePhase.UpToDate, current.Status.Phase, "la misma versión está al día");
            }
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); } catch { }
        }
    }

    private static void UpdateManagerPortableDoesNotDownload()
    {
        var bytes = new byte[4096];
        var manifestJson = BuildUpdateManifestJson("2.0.1", bytes);
        var root = Path.Combine(
            Path.GetTempPath(), "Aorus15GThermalUpdates-" + Guid.NewGuid().ToString("N"));
        var log = new FileLog(Path.Combine(root, "aorus.log"));
        Directory.CreateDirectory(root);
        try
        {
            using var manager = new UpdateManager(
                log, demo: false, currentVersion: new Version(1, 5, 0),
                handler: CreateUpdateHandler(manifestJson, bytes, "2.0.1"),
                updatesRoot: Path.Combine(root, "Updates"), installedCopy: false);
            var check = manager.CheckAsync().GetAwaiter().GetResult();
            Check(check.Attempted, "comprobación en copia portátil");
            Equal(UpdatePhase.Available, manager.Status.Phase, "detecta la nueva versión");
            Check(!manager.Status.IsInstalledCopy, "la copia es portátil");
            Check(!manager.Status.CanDownload, "una copia portátil no puede descargar para instalar");
            Check(!manager.Status.CanInstall, "una copia portátil no puede instalarse en caliente");
            Check(!manager.DownloadAsync().GetAwaiter().GetResult(), "descarga rechazada");
            Equal(UpdatePhase.Available, manager.Status.Phase, "el estado sigue siendo solo informativo");
            Check(!File.Exists(manager.GetInstallerPath(manager.Status.Manifest!)),
                "no se escribió ningún instalador");
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); } catch { }
        }
    }

    private static FakeUpdateHttpHandler CreateUpdateHandler(
        string manifestJson,
        byte[] installerBytes,
        string version)
    {
        var tag = "v" + version;
        var taggedFeed = "https://github.com/" + UpdateProtocol.Repository +
                         "/releases/download/" + tag + "/update.json";
        var installerUrl = "https://github.com/" + UpdateProtocol.Repository +
                           "/releases/download/" + tag +
                           "/Aorus15GThermal-Setup-" + version + ".exe";
        return new FakeUpdateHttpHandler(request =>
        {
            if (request.RequestUri!.AbsoluteUri == UpdateProtocol.FeedUrl)
                return new HttpResponseMessage(HttpStatusCode.Found)
                {
                    Headers = { Location = new Uri(taggedFeed) }
                };
            if (request.RequestUri.AbsoluteUri == taggedFeed)
                return BytesResponse(Encoding.UTF8.GetBytes(manifestJson), "application/json");
            if (request.RequestUri.AbsoluteUri == installerUrl)
                return BytesResponse(installerBytes, "application/octet-stream");
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });
    }

    private static string BuildUpdateManifestJson(string version, byte[] installerBytes)
    {
        var digest = Convert.ToHexString(SHA256.HashData(installerBytes)).ToLowerInvariant();
        var tag = "v" + version;
        var size = (long)installerBytes.Length;

        JsonObject Asset(string fileName) => new()
        {
            ["fileName"] = fileName,
            ["url"] = "https://github.com/" + UpdateProtocol.Repository +
                      "/releases/download/" + tag + "/" + fileName,
            ["size"] = size,
            ["sha256"] = digest
        };

        var root = new JsonObject
        {
            ["schemaVersion"] = 1,
            ["appId"] = UpdateProtocol.AppId,
            ["version"] = version,
            ["tag"] = tag,
            ["channel"] = "stable",
            ["publishedAt"] = "2026-12-31T12:00:00Z",
            ["releasePage"] = "https://github.com/" + UpdateProtocol.Repository + "/releases/tag/" + tag,
            ["assets"] = new JsonObject
            {
                ["installer"] = Asset("Aorus15GThermal-Setup-" + version + ".exe"),
                ["portableZip"] = Asset("Aorus15GThermal-" + version + "-win-x64.zip"),
                ["portableExe"] = Asset("Aorus15GThermal.exe")
            }
        };
        return root.ToJsonString();
    }

    private static HttpResponseMessage BytesResponse(byte[] bytes, string mediaType)
    {
        var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(mediaType);
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
    }

    private static void VendorHidClassification()
    {
        Equal(VendorHidAction.FnF1,
            FnF1Hotkey.ClassifyReport(2, 4, 1, new byte[] { 0x04, 0x00, 0x00, 0x84 }),
            "Fn+F1");
        Equal(VendorHidAction.BrightnessDown,
            FnF1Hotkey.ClassifyReport(2, 4, 1, new byte[] { 0x04, 0x00, 0x00, 0x7D }),
            "bajar brillo");
        Equal(VendorHidAction.BrightnessUp,
            FnF1Hotkey.ClassifyReport(2, 4, 1, new byte[] { 0x04, 0x00, 0x00, 0x7E }),
            "subir brillo");
        Check(FnF1Hotkey.IsFnF1Report(2, 4, 1, new byte[] { 0x04, 0x00, 0x00, 0x84 }),
            "informe Fn+F1 reconocido");
        Check(!FnF1Hotkey.IsFnF1Report(2, 4, 1, new byte[] { 0x04, 0x00, 0x00, 0x7D }),
            "el informe de brillo no se confunde con Fn+F1");
        Equal(VendorHidAction.None,
            FnF1Hotkey.ClassifyReport(2, 4, 1, new byte[] { 0x04, 0x00, 0x01, 0x85 }),
            "volumen no se interpreta como brillo");
        Equal(VendorHidAction.None,
            FnF1Hotkey.ClassifyReport(2, 4, 1, new byte[] { 0x04, 0x00, 0x00, 0x85 }),
            "release de volumen ignorado");
        Equal(VendorHidAction.None,
            FnF1Hotkey.ClassifyReport(2, 7, 1, new byte[] { 0x04, 0x00, 0x00, 0x7E }),
            "tamaño HID distinto rechazado");
        Equal(VendorHidAction.None,
            FnF1Hotkey.ClassifyReport(1, 4, 1, new byte[] { 0x04, 0x00, 0x00, 0x7E }),
            "tipo que no es HID rechazado");
        Equal(VendorHidAction.None,
            FnF1Hotkey.ClassifyReport(2, 4, 1, new byte[] { 0x04, 0x00, 0x00 }),
            "informe corto rechazado");
    }

    private static void QuickUiRefreshes()
    {
        using var host = new Form
        {
            ShowInTaskbar = false,
            StartPosition = FormStartPosition.Manual,
            Location = new Point(-3000, -3000),
            ClientSize = new Size(360, 320)
        };
        using var gauge = new GaugeCard { Bounds = new Rectangle(0, 0, 300, 220) };
        using var metric = new MetricCard { Bounds = new Rectangle(0, 220, 300, 96) };
        host.Controls.Add(gauge);
        host.Controls.Add(metric);
        host.Show();
        Application.DoEvents();

        var gaugeInvalidated = 0;
        gauge.Invalidated += (_, _) => gaugeInvalidated++;
        gauge.Value = 42;
        Application.DoEvents();
        Check(gaugeInvalidated > 0, "GaugeCard.Value debe invalidar el control");
        var afterFirst = gaugeInvalidated;
        gauge.Value = 42;
        Application.DoEvents();
        Equal(afterFirst, gaugeInvalidated, "asignar el mismo valor no debe repintar de más");
        gauge.Value = 43;
        Application.DoEvents();
        Check(gaugeInvalidated > afterFirst, "un valor nuevo debe invalidar el gauge");
        var afterValue = gaugeInvalidated;
        gauge.SubTitle = "CPU de prueba";
        Application.DoEvents();
        Check(gaugeInvalidated > afterValue, "un subtítulo nuevo debe invalidar el gauge");

        var metricInvalidated = 0;
        metric.Invalidated += (_, _) => metricInvalidated++;
        metric.Value = "50 %";
        Application.DoEvents();
        Check(metricInvalidated > 0, "MetricCard.Value debe invalidar el control");
        var afterMetric = metricInvalidated;
        metric.Value = "50 %";
        Application.DoEvents();
        Equal(afterMetric, metricInvalidated, "asignar el mismo valor a la métrica no repinta de más");
        metric.Value = "51 %";
        Application.DoEvents();
        Check(metricInvalidated > afterMetric, "un valor nuevo debe invalidar la métrica");
        host.Close();

        using (var slider = new SlimSlider { Minimum = 0, Maximum = 100, Step = 5, Value = 50 })
        {
            var commits = 0;
            slider.ValueCommitted += (_, _) => commits++;
            slider.Value = 60;
            Equal(0, commits, "un cambio programático no debe confirmar el slider");
            var onKeyDown = typeof(SlimSlider).GetMethod(
                "OnKeyDown", BindingFlags.Instance | BindingFlags.NonPublic);
            Check(onKeyDown is not null, "se debe poder invocar OnKeyDown en la prueba");
            onKeyDown!.Invoke(slider, new object[] { new KeyEventArgs(Keys.Right) });
            Equal(65, slider.Value, "la flecha derecha aumenta un paso");
            Equal(1, commits, "la interacción del usuario confirma el valor del slider");
        }
    }

    private static void OsdNoActivation()
    {
        Application.DoEvents();
        var foreground = GetForegroundWindow();
        using var osd = new OsdForm();
        osd.ShowBrightness(65);
        Application.DoEvents();
        Check(osd.Visible, "el OSD de brillo debe quedar visible");
        Equal(QuickSettingKind.Brightness, osd.Kind, "tipo brillo");
        Equal(65, osd.Value, "valor de brillo");
        Equal(foreground, GetForegroundWindow(), "mostrar el OSD de brillo no debe activar otra ventana");
        osd.ShowVolume(35, true);
        Application.DoEvents();
        Equal(QuickSettingKind.Volume, osd.Kind, "tipo volumen");
        Equal(35, osd.Value, "valor de volumen");
        Check(osd.Muted, "estado silenciado");
        Equal(foreground, GetForegroundWindow(), "mostrar el OSD de volumen no debe activar otra ventana");
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    private static void ApplyPlan(SimulationState state, FanMode mode, int percent)
    {
        foreach (var call in FanMath.BuildPlan(mode, percent))
            state.ApplyCall(call.Method, call.Args);
    }

    private static void SimulationThermalResponse()
    {
        static double SettledCpuTemp(int fanPercent)
        {
            var state = new SimulationState();
            ApplyPlan(state, FanMode.Fixed, fanPercent);
            state.ReportCpuLoad(100);
            for (var i = 0; i < 80; i++) state.Read();
            return state.Read().CpuTemp!.Value;
        }

        var lowFan = SettledCpuTemp(30);
        var highFan = SettledCpuTemp(100);
        Check(lowFan > highFan + 3, "más ventilador debe enfriar la CPU simulada");

        var gpuState = new SimulationState { SimulatedGpuLoad = 80 };
        ApplyPlan(gpuState, FanMode.Fixed, 50);
        gpuState.ReportCpuLoad(10);
        for (var i = 0; i < 80; i++) gpuState.Read();
        var frame = gpuState.Read();
        Check(frame.GpuTemp is > 65, "la carga GPU simulada calienta la GPU");
        Check(frame.GpuTemp > frame.CpuTemp, "con juego la GPU puede dominar la temperatura máxima");
    }

    private static void Run(string name, Action test)
    {
        try
        {
            test();
            _passed++;
            Console.WriteLine($"  OK    {name}");
        }
        catch (Exception ex)
        {
            _failed++;
            Console.WriteLine($"  FALLO {name}");
            Console.WriteLine($"        {ex.Message}");
        }
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    private static void Equal<T>(T expected, T actual, string message)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new Exception($"{message}: esperado «{expected}», obtenido «{actual}»");
    }
}

internal sealed class FakeUpdateHttpHandler : HttpMessageHandler
{
    private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;

    public FakeUpdateHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) =>
        _responder = responder;

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_responder(request));
    }
}
