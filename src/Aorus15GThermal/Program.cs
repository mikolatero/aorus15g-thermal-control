using Aorus15GThermal.Core;

namespace Aorus15GThermal;

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();

        var demo = args.Any(a => a.Equals("--demo", StringComparison.OrdinalIgnoreCase));
        var demoHot = args.Any(a => a.Equals("--demo-hot", StringComparison.OrdinalIgnoreCase));
        var startInTray = args.Any(a => a.Equals("--tray", StringComparison.OrdinalIgnoreCase));
        const string mutexName = @"Local\Aorus15GThermal_SingleInstance";
        const string showEventName = @"Local\Aorus15GThermal_Show";
        Mutex? mutex = null;
        EventWaitHandle? showEvent = null;
        if (!demo)
        {
            mutex = new Mutex(true, mutexName, out var firstInstance);
            if (!firstInstance)
            {
                var signaled = false;
                for (var i = 0; i < 10 && !signaled; i++)
                {
                    try
                    {
                        using var existing = EventWaitHandle.OpenExisting(showEventName);
                        existing.Set();
                        signaled = true;
                    }
                    catch (WaitHandleCannotBeOpenedException)
                    {
                        Thread.Sleep(100);
                    }
                    catch
                    {
                        break;
                    }
                }
                if (!signaled)
                {
                    MessageBox.Show(
                        "AORUS 15G Thermal Control ya está abierto.\n\n" +
                        "Busca el icono en la bandeja del sistema para abrir la ventana o salir.",
                        "AORUS 15G · Thermal Control",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }
                mutex.Dispose();
                return;
            }
            try
            {
                showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, showEventName);
            }
            catch
            {
                showEvent = null;
            }
        }

        var settingsStore = new SettingsStore(demo);
        var settings = settingsStore.Load();
        var fileLog = new FileLog(settingsStore.LogPath);
        fileLog.Write("INFO",
            $"Inicio de AORUS 15G Thermal Control {(demo ? "(SIMULACIÓN)" : "(hardware real)")}" +
            $"{(startInTray ? " en la bandeja" : string.Empty)}.");
        if (!string.IsNullOrWhiteSpace(settingsStore.LastError))
            fileLog.Write("WARN", "Configuración no válida; se usan valores por defecto: " + settingsStore.LastError);

        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => HandleFatal(fileLog, e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => HandleFatal(fileLog, e.ExceptionObject as Exception);

        IFirmware firmware;
        ISensorFeed sensorFeed;
        WindowsSensorFeed? windowsFeed = null;
        if (demo)
        {
            var simulation = new SimulationState(demoHot);
            firmware = new SimulatedFirmware(simulation);
            sensorFeed = new SimulatedSensorFeed(simulation);
        }
        else
        {
            firmware = new WmiFirmware();
            windowsFeed = new WindowsSensorFeed(fileLog);
            sensorFeed = windowsFeed;
        }

        ISystemStatusProvider systemStatus = demo
            ? new SimulationSystemStatusProvider()
            : new WindowsSystemStatusProvider();
        using var controller = new ThermalController(
            firmware,
            sensorFeed,
            settings,
            TimeSpan.FromSeconds(2),
            historyLimit: 300,
            systemStatus: systemStatus);
        controller.LogAdded += fileLog.Write;

        using var form = new MainForm(controller, settingsStore, fileLog, demo, windowsFeed, startInTray);
        var stopThreads = new ManualResetEventSlim(false);
        Thread? showThread = null;
        if (showEvent is not null)
        {
            showThread = new Thread(() =>
            {
                while (!stopThreads.IsSet)
                {
                    if (!showEvent.WaitOne(400)) continue;
                    for (var attempt = 0; attempt < 30 && !stopThreads.IsSet; attempt++)
                    {
                        try
                        {
                            if (form.IsHandleCreated)
                            {
                                form.BeginInvoke(new Action(form.ShowMainWindow));
                                break;
                            }
                        }
                        catch
                        {
                            break;
                        }
                        Thread.Sleep(100);
                    }
                }
            })
            {
                IsBackground = true,
                Name = "Aorus15GThermalShowInstance"
            };
            showThread.Start();
        }

        Application.Run(form);
        stopThreads.Set();
        if (showThread is not null)
        {
            try { showThread.Join(1500); } catch { }
        }
        showEvent?.Dispose();
        fileLog.Write("INFO", "Proceso finalizado.");
        if (mutex is not null)
        {
            try { mutex.ReleaseMutex(); } catch { }
            mutex.Dispose();
        }
    }

    private static void HandleFatal(FileLog log, Exception? exception)
    {
        var message = exception?.ToString() ?? "Error desconocido";
        log.Write("ERROR", "Excepción no controlada: " + message);
        MessageBox.Show(
            "Se produjo un error inesperado. La aplicación intentará mantener el perfil Normal.\n\n" +
            message + "\n\nEl detalle se ha guardado en:\n" + log.Path,
            "AORUS 15G · Thermal Control",
            MessageBoxButtons.OK,
            MessageBoxIcon.Error);
    }
}
