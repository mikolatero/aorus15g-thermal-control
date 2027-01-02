using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Diagnostics;
using Aorus15GThermal;
using Aorus15GThermal.Core;

namespace UiTour;

internal static class Program
{
    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out Rect rect);

    [DllImport("user32.dll")]
    private static extern bool PrintWindow(IntPtr hWnd, IntPtr hdc, uint flags);

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left, Top, Right, Bottom;
    }

    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        var output = args.Length > 0
            ? args[0]
            : Path.Combine(Environment.CurrentDirectory, "analysis", "screenshots");
        Directory.CreateDirectory(output);
        var store = new SettingsStore(demo: true);
        var settings = store.Load();
        var log = new FileLog(store.LogPath);
        var simulation = new SimulationState(args.Contains("--hot"));
        var servicesMode = args.Contains("--services");
        var quickMode = args.Contains("--quick");
        var quickLive = args.Contains("--quick-live");
        using var controller = new ThermalController(
            new SimulatedFirmware(simulation),
            new SimulatedSensorFeed(simulation),
            settings,
            TimeSpan.FromSeconds(1),
            400,
            new SimulationSystemStatusProvider());
        controller.LogAdded += log.Write;
        using var form = new MainForm(controller, store, log, !servicesMode, null);
        form.Shown += async (_, _) =>
        {
            try
            {
                if (quickMode)
                {
                    await Task.Delay(700);
                    form.ShowPage(8);
                    await Task.Delay(900);
                    Capture(form, Path.Combine(output, "quick-controles.png"));
                    form.ShowBrightnessOsdPreview();
                    await Task.Delay(250);
                    if (form.OsdWindow.Visible)
                        Capture(form.OsdWindow, Path.Combine(output, "quick-osd-brillo.png"));
                    form.ShowVolumeOsdPreview();
                    await Task.Delay(250);
                    if (form.OsdWindow.Visible)
                        Capture(form.OsdWindow, Path.Combine(output, "quick-osd-volumen.png"));
                    if (quickLive && servicesMode)
                    {
                        var brightness0 = form.BrightnessPercent;
                        var volume0 = form.VolumePercent;
                        var muted0 = form.IsVolumeMuted;
                        var brightnessWasAvailable = form.IsBrightnessAvailable;
                        log.Write("INFO",
                            $"UiTour: controles reales iniciales brillo={brightness0}%, volumen={volume0}%, silencio={muted0}.");
                        try
                        {
                            if (form.IsBrightnessAvailable)
                            {
                                await form.StepBrightnessAsync(-10);
                                await Task.Delay(250);
                                    log.Write("INFO", $"UiTour: brillo tras -10% = {form.BrightnessPercent}%; OSD visible={form.OsdWindow.Visible}.");
                            }
                            if (form.IsVolumeAvailable)
                            {
                                form.StepVolume(-5);
                                await Task.Delay(250);
                                log.Write("INFO", $"UiTour: volumen tras -5% = {form.VolumePercent}%; OSD visible={form.OsdWindow.Visible}.");
                            }
                        }
                        finally
                        {
                            if (brightnessWasAvailable)
                                await form.SetBrightnessAsync(brightness0);
                            if (form.IsVolumeAvailable)
                            {
                                if (muted0)
                                {
                                    form.SetVolumePercent(volume0);
                                    form.SetVolumeMuted(true);
                                }
                                else
                                {
                                    form.SetVolumeMuted(false);
                                    form.SetVolumePercent(volume0);
                                }
                            }
                            log.Write("INFO",
                                $"UiTour: controles restaurados brillo={form.BrightnessPercent}%, volumen={form.VolumePercent}%, silencio={form.IsVolumeMuted}.");
                        }
                    }
                    form.ExitApplication();
                    return;
                }

                if (servicesMode)
                {
                    await Task.Delay(3000);
                    var original = form.GetCurrentWindowsPowerMode();
                    form.SetPowerModeLinkEnabled(true);
                    await Task.Delay(700);
                    var normal = form.GetCurrentWindowsPowerMode();
                    await form.ApplyFanModeAsync(FanMode.Quiet);
                    await Task.Delay(500);
                    var quiet = form.GetCurrentWindowsPowerMode();
                    await form.ApplyFanModeAsync(FanMode.Gaming);
                    await Task.Delay(500);
                    var gaming = form.GetCurrentWindowsPowerMode();
                    await form.ApplyFanModeAsync(FanMode.Normal);
                    await Task.Delay(500);
                    var backToNormal = form.GetCurrentWindowsPowerMode();
                    form.SetHudEnabled(true);
                    form.SetThermalLoggingEnabled(true);
                    await Task.Delay(2500);
                    form.ShowPage(7);
                    await Task.Delay(700);
                    Capture(form, Path.Combine(output, "services-sistema.png"));
                    form.SetPowerModeLinkEnabled(false);
                    await Task.Delay(700);
                    var restored = form.GetCurrentWindowsPowerMode();
                    log.Write("INFO",
                        "UiTour: enlace de energía " +
                        $"original={WindowsPowerLink.Label(original)}, " +
                        $"Normal={WindowsPowerLink.Label(normal)}, " +
                        $"Silencioso={WindowsPowerLink.Label(quiet)}, " +
                        $"Gaming={WindowsPowerLink.Label(gaming)}, " +
                        $"Normal2={WindowsPowerLink.Label(backToNormal)}, " +
                        $"restaurado={WindowsPowerLink.Label(restored)}.");
                    form.ExitApplication();
                    return;
                }

                await Task.Delay(3500);
                Capture(form, Path.Combine(output, "01-resumen.png"));
                form.SetHudEnabled(true);
                form.SetThermalLoggingEnabled(true);
                await Task.Delay(1400);
                if (form.HudWindow is { Visible: true } hud)
                    Capture(hud, Path.Combine(output, "10-hud.png"));
                log.Write(form.IsHudVisible ? "INFO" : "ERROR",
                    form.IsHudVisible ? "UiTour: HUD visible y actualizado." : "UiTour: HUD no visible.");

                await Task.Run(() => controller.ToggleMaxFanHotkey());
                await Task.Delay(1600);
                Capture(form, Path.Combine(output, "01b-fn-f1-temporal.png"));
                form.ShowPage(1);
                await Task.Delay(600);
                Capture(form, Path.Combine(output, "01c-fn-f1-ventiladores.png"));
                form.ShowPage(0);
                await Task.Delay(300);
                await Task.Run(() => controller.ToggleMaxFanHotkey());
                await Task.Delay(800);

                form.ShowPage(1);
                await form.ApplyFanModeAsync(FanMode.Fixed, 60);
                await Task.Delay(1800);
                Capture(form, Path.Combine(output, "02-ventiladores.png"));

                form.ShowPage(2);
                await form.ApplyFanModeAsync(FanMode.Curve);
                await Task.Delay(1800);
                Capture(form, Path.Combine(output, "03-curva.png"));
                Capture(form, Path.Combine(output, "03b-curva-editor.png"));

                // Calibración con calor de GPU simulado (como si hubiera un juego en marcha).
                form.ShowPage(3);
                await Task.Delay(700);
                Capture(form, Path.Combine(output, "03c-calibracion.png"));
                simulation.SimulatedGpuLoad = 70;
                var calibrationOptions = new CurveCalibrationOptions
                {
                    TargetTemperatureC = 80,
                    LoadSteps = new[] { 25, 50, 75, 100 },
                    SecondsPerStage = 30,
                    ToleranceC = 2,
                    ExtensionSeconds = 6,
                    MaxExtensionSeconds = 30
                };
                // Comprobar que el botón Normal (cabecera) detiene una calibración en curso.
                var preflightStarted = await form.StartCurveCalibrationAsync(calibrationOptions);
                if (preflightStarted)
                {
                    await Task.Delay(3000);
                    await form.ApplyFanModeAsync(FanMode.Normal);
                    await Task.Delay(600);
                    var stoppedByNormal = !form.Controller.IsCurveCalibrationActive &&
                                          form.Controller.State.Mode == FanMode.Normal;
                    log.Write(stoppedByNormal ? "INFO" : "ERROR",
                        stoppedByNormal
                            ? "UiTour: Normal detuvo la calibración y restauró el perfil."
                            : "UiTour: Normal no detuvo la calibración.");
                }

                var calibrationStarted = await form.StartCurveCalibrationAsync(calibrationOptions);
                log.Write(calibrationStarted ? "INFO" : "ERROR",
                    calibrationStarted
                        ? "UiTour: calibración iniciada con carga de GPU simulada."
                        : "UiTour: no se pudo iniciar la calibración.");
                if (calibrationStarted)
                {
                    await Task.Delay(24000);
                    Capture(form, Path.Combine(output, "03d-calibracion-en-curso.png"));
                    var watch = Stopwatch.StartNew();
                    while (form.Controller.IsCurveCalibrationActive && watch.Elapsed < TimeSpan.FromMinutes(4))
                        await Task.Delay(500);
                    await Task.Delay(900);
                    var calibration = form.Controller.CurrentCurveCalibrationResult;
                    log.Write(calibration?.Phase == CurveCalibrationPhase.Completed ? "INFO" : "WARN",
                        $"UiTour: calibración {calibration?.Phase.ToString() ?? "sin resultado"}; " +
                        $"curva {calibration?.FinalCurve.Count ?? 0} puntos; " +
                        $"CPU máx {calibration?.PeakCpuTempC:0.0} °C; GPU máx {calibration?.PeakGpuTempC:0.0} °C.");
                    Capture(form, Path.Combine(output, "03e-calibracion-resultado.png"));
                }
                simulation.SimulatedGpuLoad = 0;

                form.UpdateAutomationFromView(
                    true,
                    FanMode.Normal,
                    FanMode.Quiet,
                    new[]
                    {
                        new GameProfileRule { Executable = "Cyberpunk2077.exe", Mode = FanMode.Gaming },
                        new GameProfileRule { Executable = "ForzaHorizon5.exe", Mode = FanMode.Curve }
                    },
                    15);
                await Task.Delay(500);
                form.ShowPage(4);
                await Task.Delay(900);
                Capture(form, Path.Combine(output, "04-automatizacion.png"));

                form.ShowPage(5);
                await Task.Delay(500);
                await form.StartThermalTestAsync(30);
                await Task.Delay(4500);
                Capture(form, Path.Combine(output, "05-test-termico.png"));
                await form.StopThermalTestAsync();
                await Task.Delay(900);
                Capture(form, Path.Combine(output, "05b-test-cancelado.png"));

                form.ShowPage(6);
                await Task.Delay(6500);
                Capture(form, Path.Combine(output, "06-diagnostico.png"));

                form.ShowPage(7);
                await Task.Delay(1300);
                Capture(form, Path.Combine(output, "11-sistema.png"));
                var logStats = form.ThermalLogger.GetStats();
                log.Write(logStats.SampleCount > 0 ? "INFO" : "ERROR",
                    $"UiTour: registro térmico con {logStats.SampleCount} muestras; archivo {logStats.CurrentPath ?? "sin archivo"}.");

                form.ShowPage(8);
                await Task.Delay(800);
                Capture(form, Path.Combine(output, "12-brillo-sonido.png"));
                form.ShowBrightnessOsdPreview();
                await Task.Delay(250);
                if (form.OsdWindow.Visible)
                    Capture(form.OsdWindow, Path.Combine(output, "13-osd-brillo.png"));
                form.ShowVolumeOsdPreview();
                await Task.Delay(250);
                if (form.OsdWindow.Visible)
                    Capture(form.OsdWindow, Path.Combine(output, "14-osd-volumen.png"));

                form.Size = new Size(1180, 740);
                form.ShowPage(0);
                await Task.Delay(900);
                Capture(form, Path.Combine(output, "07-resumen-compacto.png"));
                form.ShowPage(2);
                await Task.Delay(700);
                Capture(form, Path.Combine(output, "08-curva-compacta.png"));
                form.ShowPage(3);
                await Task.Delay(700);
                Capture(form, Path.Combine(output, "09-calibracion-compacta.png"));

                // Cerrar la ventana debe ocultarla en la bandeja, no terminar la app.
                form.Close();
                await Task.Delay(700);
                log.Write(form.Visible ? "ERROR" : "INFO",
                    form.Visible ? "UiTour: la ventana no se ocultó en bandeja." : "UiTour: cierre de ventana ocultado en bandeja correctamente.");
                log.Write(form.IsHudVisible ? "INFO" : "WARN",
                    form.IsHudVisible ? "UiTour: el HUD permanece visible con la ventana en bandeja." : "UiTour: el HUD se ocultó al cerrar la ventana.");
                form.ExitApplication();
            }
            catch (Exception ex)
            {
                log.Write("ERROR", "UiTour: " + ex);
            }
            finally
            {
                if (servicesMode && !form.IsDisposed)
                {
                    try { form.SetPowerModeLinkEnabled(false); } catch { }
                }
                if (!form.IsDisposed) form.ExitApplication();
            }
        };
        Application.Run(form);
    }

    private static void Capture(Form form, string path)
    {
        GetWindowRect(form.Handle, out var rect);
        var width = Math.Max(1, rect.Right - rect.Left);
        var height = Math.Max(1, rect.Bottom - rect.Top);
        using var bitmap = new Bitmap(width, height);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            var hdc = graphics.GetHdc();
            try
            {
                PrintWindow(form.Handle, hdc, 2);
            }
            finally
            {
                graphics.ReleaseHdc(hdc);
            }
        }
        bitmap.Save(path, ImageFormat.Png);
    }
}
