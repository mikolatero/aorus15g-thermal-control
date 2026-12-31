using Aorus15GThermal;
using Aorus15GThermal.Core;
using Aorus15GThermal.UI;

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
