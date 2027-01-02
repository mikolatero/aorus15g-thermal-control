using Aorus15GThermal.Core;
using System.Reflection;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Aorus15GThermal.Tests;

internal static class Program
{
    private static int _passed;
    private static int _failed;

    private static int Main()
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        Console.WriteLine("AORUS 15G Thermal Control · pruebas de lógica");
        Console.WriteLine("================================================");

        Run("Duty: 30–100 % en pasos de 5 → bytes 68–229", DutyMapping);
        Run("Plan Normal / Silencioso / Gaming", PlanAutoModes);
        Run("Plan Manual / Auto limitado / Turbo", PlanFixedModes);
        Run("Interpolación y saneado de curva", CurveMath);
        Run("Arranque seguro en Normal con métodos opcionales ausentes", StartupAndOptionalMethods);
        Run("Aplicar Manual y Auto limitado; fracaso recupera Normal", ApplyAndRecover);
        Run("Guardián térmico: 2 muestras para entrar, 10 para salir", GuardLifecycle);
        Run("Curva: subida inmediata y bajada tras 4 muestras", CurveRamp);
        Run("Curva: sin sensores vuelve a Normal y se reanuda al recuperar", CurveSensorLoss);
        Run("Guardián: sin sensores vuelve a Normal tras 15 muestras", GuardSensorLoss);
        Run("Turbo no dispara el guardián", TurboSkipsGuard);
        Run("Cierre restaura Normal (y respeta la opción desactivada)", ShutdownBehavior);
        Run("Curva sin temperatura no se activa", CurveNeedsTemperature);
        Run("Fn+F1: máximo temporal, restaura curva y pausa guardián/curva", HotkeyToggleCurve);
        Run("Fn+F1: restaura Manual fijo con su porcentaje", HotkeyToggleFixed);
        Run("Fn+F1: no cambia nada en Turbo ni con guardián activo", HotkeyNoOps);
        Run("Fn+F1: curva sin sensores restaura Normal", HotkeyCurveSensorLoss);
        Run("Fn+F1: cerrar con opción desactivada restaura Normal", HotkeyShutdownRestoresNormal);
        Run("Fn+F1: aplicar un perfil desde la UI cancela el máximo temporal", HotkeyCancelledByMode);
        Run("Automático: perfiles por corriente/batería", AutoPowerProfiles);
        Run("Automático: regla de juego, salida y perfil base", AutoGameRule);
        Run("Automático: un cambio manual durante el juego no se revierte", AutoGameManualOverride);
        Run("Automático: cambio de energía durante el juego", AutoPowerChangeDuringGame);
        Run("Automático: desactivado no cambia perfiles", AutoDisabled);
        Run("Fn+F1: temporizador por defecto y finalización automática", TemporaryMaxTimer);
        Run("Test térmico: carga, enfriamiento y veredicto", ThermalTestBasic);
        Run("Test térmico: detección de limitación térmica", ThermalTestThrottling);
        Run("Test térmico: sin frecuencia no inventa limitación", ThermalTestWithoutFrequency);
        Run("Test térmico: CSV exportable", ThermalTestCsvExport);
        Run("Test térmico: controlador bloquea perfiles mientras dura", ThermalTestControllerGuard);
        Run("Calibración: fases, ajuste de velocidad y curva final", CurveCalibrationStages);
        Run("Calibración: la GPU participa cuando es la temperatura mayor", CurveCalibrationGpu);
        Run("Calibración: aborta por temperatura y no aplica curva", CurveCalibrationAbort);
        Run("Calibración: cancelar y falta de temperatura no construyen curva", CurveCalibrationCancelAndMissing);
        Run("Calibración: curva monótona con anclas y duplicados", CurveCalibrationCurveBuilder);
        Run("Calibración: controlador bloquea perfiles/Fn+F1 y cancelar restaura", CurveCalibrationControllerBlock);
        Run("Calibración: valida objetivo frente al guardián", CurveCalibrationValidation);
        Run("Calibración: éxito aplica la curva y actualiza ajustes", CurveCalibrationControllerSuccess);
        Run("Calibración: alta temperatura restaura Normal", CurveCalibrationControllerAbort);
        Run("Registro térmico: CSV con cabecera y columnas", ThermalLogCsvFormat);
        Run("Energía de Windows: mapeo de perfiles", WindowsPowerMapping);
        Run("Actualizador: manifiesto v1 y comparación numérica de versiones", UpdateManifestAndVersion);
        Run("Actualizador: rechaza campos y activos inválidos", UpdateManifestRejectsInvalid);
        Run("Actualizador: descarga, verifica SHA-256 y reporta progreso", UpdateDownloadValid);
        Run("Actualizador: descarga inválida no deja archivo final", UpdateDownloadRejectsInvalid);
        Run("Actualizador: lector sigue redirecciones de GitHub y limita tamaño", UpdateFeedClientBehavior);
        Run("Controles rápidos: pasos, límites y conversión de volumen", QuickControlMathBehavior);

        Console.WriteLine();
        Console.WriteLine($"Resultado: {_passed} correctas, {_failed} fallidas.");
        return _failed == 0 ? 0 : 1;
    }

    private static void DutyMapping()
    {
        var expected = new Dictionary<int, int>
        {
            [30] = 68, [35] = 80, [40] = 91, [45] = 103, [50] = 114,
            [55] = 125, [60] = 137, [65] = 148, [70] = 160, [75] = 171,
            [80] = 183, [85] = 194, [90] = 206, [95] = 217, [100] = 229
        };
        foreach (var pair in expected)
            Equal(pair.Value, FanMath.DutyFromPercent(pair.Key), $"duty {pair.Key}%");

        Equal(30, FanMath.ClampPercent(1), "clamp low");
        Equal(100, FanMath.ClampPercent(180), "clamp high");
        Equal(35, FanMath.ClampPercent(33), "round 33→35");
        Equal(40, FanMath.ClampPercent(37.5), "round 37.5→40 (away from zero on 7.5 steps)");
        Equal(70, FanMath.ClampPercent(71), "round 71→70");
    }

    private static void PlanAutoModes()
    {
        var normal = FanMath.BuildPlan(FanMode.Normal);
        Equal("SetFixedFanStatus,SetStepFanStatus,SetAutoFanStatus,SetNvThermalTarget", Methods(normal), "normal sequence");
        Equal(0, Convert.ToInt32(normal[0].Args["Data"]), "normal fixed=0");
        Equal(0, Convert.ToInt32(normal[1].Args["Data"]), "normal step=0");
        Equal(0, Convert.ToInt32(normal[2].Args["Data"]), "normal auto=0");
        Equal(0, Convert.ToInt32(normal[3].Args["Data"]), "normal nv=0");
        Check(normal[3].Optional, "NvThermalTarget optional");

        var quiet = FanMath.BuildPlan(FanMode.Quiet);
        Equal(0, Convert.ToInt32(quiet[2].Args["Data"]), "quiet auto=0");
        Equal(1, Convert.ToInt32(quiet[3].Args["Data"]), "quiet nv=1");

        var gaming = FanMath.BuildPlan(FanMode.Gaming);
        Equal(0, Convert.ToInt32(gaming[1].Args["Data"]), "gaming step=0");
        Equal(1, Convert.ToInt32(gaming[2].Args["Data"]), "gaming auto=1");
        Equal(0, Convert.ToInt32(gaming[3].Args["Data"]), "gaming nv=0");
    }

    private static void PlanFixedModes()
    {
        var manual = FanMath.BuildPlan(FanMode.Fixed, 60);
        Equal("SetAutoFanStatus,SetFixedFanStatus,SetStepFanStatus,SetNvThermalTarget,SetFixedFanStatus,SetFixedFanSpeed,SetGPUFanDuty", Methods(manual), "manual sequence");
        Equal(0, Convert.ToInt32(manual[0].Args["Data"]), "manual auto=0");
        Equal(0, Convert.ToInt32(manual[1].Args["Data"]), "manual fixed off");
        Equal(1, Convert.ToInt32(manual[2].Args["Data"]), "manual step=1");
        Equal(1, Convert.ToInt32(manual[4].Args["Data"]), "manual fixed on");
        Equal(137, Convert.ToInt32(manual[5].Args["Data"]), "manual speed at 60%");
        Equal(137, Convert.ToInt32(manual[6].Args["Data"]), "manual gpu duty at 60%");
        Check(manual[3].Optional && manual[6].Optional, "manual optional methods");
        Check(!manual[5].Optional, "fixed speed essential");

        var capped = FanMath.BuildPlan(FanMode.CappedAuto, 70);
        Equal("SetAutoFanStatus,SetFixedFanStatus,SetStepFanStatus,SetNvThermalTarget,SetFanAdjustStatus", Methods(capped), "cap sequence");
        Equal(160, Convert.ToInt32(capped[4].Args["Data"]), "cap speed at 70%");
        Check(!capped[4].Optional, "cap method essential");

        var turbo = FanMath.BuildPlan(FanMode.Turbo, 30);
        Equal(229, Convert.ToInt32(turbo[5].Args["Data"]), "turbo ignores percent argument and uses 229");
        var curve = FanMath.BuildPlan(FanMode.Curve, 44);
        Equal(45, FanMath.ClampPercent(44), "curve target quantized");
        Equal(FanMath.DutyFromPercent(45), Convert.ToInt32(curve[5].Args["Data"]), "curve duty");
    }

    private static void CurveMath()
    {
        var d = FanMath.DefaultCurve();
        Equal(30, FanMath.Interpolate(d, 20), "below first");
        Equal(30, FanMath.Interpolate(d, 40), "exact first");
        Equal(35, FanMath.Interpolate(d, 50), "interpolated and rounded");
        Equal(65, FanMath.Interpolate(d, 78), "exact middle");
        Equal(100, FanMath.Interpolate(d, 120), "above last");

        var simple = new[] { new CurvePoint(80, 80), new CurvePoint(60, 50) };
        Equal(65, FanMath.Interpolate(simple, 70), "unordered input and 65% rounding");
        var sanitized = FanMath.SanitizeCurve(new[]
        {
            new CurvePoint(80, 40), new CurvePoint(60, 70), new CurvePoint(60, 50),
            new CurvePoint(110, 200), new CurvePoint(10, 5)
        });
        Check(sanitized.Zip(sanitized.Skip(1)).All(p => p.First.Temperature < p.Second.Temperature), "strictly increasing temperatures");
        Check(sanitized.Zip(sanitized.Skip(1)).All(p => p.First.Percent <= p.Second.Percent), "non-decreasing speeds");
        Check(sanitized.All(p => p.Temperature >= 30 && p.Temperature <= 100), "temperature bounds");
        Check(sanitized.All(p => p.Percent >= 30 && p.Percent <= 100 && p.Percent % 5 == 0), "percent bounds and step");
        Check(FanMath.SanitizeCurve(Array.Empty<CurvePoint>()).Count == 8, "invalid/empty curve falls back to default");
        var tooMany = Enumerable.Range(0, 15).Select(i => new CurvePoint(30 + i * 4, 30 + i * 5)).ToList();
        Check(FanMath.SanitizeCurve(tooMany).Count == 8, "more than 8 points reduced to 8");
    }

    private static void StartupAndOptionalMethods()
    {
        var fw = new FakeFirmware();
        fw.FailMethods.Add("SetNvThermalTarget");
        fw.FailMethods.Add("SetGPUFanDuty");
        var sensors = new FakeSensors(new SensorFrame { CpuTemp = 55, GpuTemp = 48 });
        using var c = Create(fw, sensors);
        c.Start(false);

        Equal(FanMode.Normal, c.State.Mode, "starts in Normal");
        Equal(Methods(FanMath.BuildPlan(FanMode.Normal)), string.Join(",", fw.Calls.Select(x => x.Method)), "Normal plan executed");
        Check(c.State.FirmwareAvailable, "FW available");
        Check(c.Logs.Any(l => l.Level == LogLevel.Success && l.Message.Contains("Normal aplicado")), "startup success log");

        var start = fw.Calls.Count;
        var ok = c.RequestMode(FanMode.Fixed, 60);
        Check(ok, "manual succeeds despite missing optional methods");
        Equal(FanMode.Fixed, c.State.Mode, "Fixed mode active");
        Equal(60, c.State.EffectivePercent, "effective 60");
        var calls = fw.Calls.Skip(start).ToList();
        Check(calls.Any(x => x.Method == "SetGPUFanDuty" && !x.Ok), "missing GPU duty tolerated");
        Check(calls.Any(x => x.Method == "SetNvThermalTarget" && !x.Ok), "missing NV thermal target tolerated");

        c.RequestMode(FanMode.Normal);
        c.RequestMode(FanMode.Fixed, 60);
        var warnings = c.Logs.Count(l => l.Level == LogLevel.Warning && l.Message.Contains("Método opcional"));
        Equal(2, warnings, "optional-method warning emitted once per method");
    }

    private static void ApplyAndRecover()
    {
        var fw = new FakeFirmware();
        var sensors = new FakeSensors(new SensorFrame { CpuTemp = 50, GpuTemp = 45 });
        using var c = Create(fw, sensors);
        c.Start(false);
        c.PollOnce();

        Check(c.RequestMode(FanMode.CappedAuto, 70), "cap applies");
        Equal(FanMode.CappedAuto, c.State.Mode, "cap mode");
        Equal(70, c.State.EffectivePercent, "cap effective");
        Equal(70, c.SnapshotSettings().CappedAutoPercent, "cap saved in settings");

        Check(c.RequestMode(FanMode.Fixed, 44), "manual percent quantized");
        Equal(45, c.State.EffectivePercent, "manual rounded to 45");
        Equal(45, c.SnapshotSettings().FixedPercent, "fixed saved quantized");

        // The fixed speed setter fails after Step=1 and Fixed=1 have already been sent.
        fw.FailMethods.Add("SetFixedFanSpeed");
        var before = fw.Calls.Count;
        Check(!c.RequestMode(FanMode.Fixed, 80), "manual fails");
        Equal(FanMode.Normal, c.State.Mode, "failed apply recovers Normal");
        var recovery = fw.Calls.Skip(before).ToList();
        Check(recovery.Any(x => x.Method == "SetFixedFanSpeed" && !x.Ok), "failed speed call recorded");
        var lastFour = recovery.TakeLast(4).Select(x => x.Method).ToList();
        Equal("SetFixedFanStatus,SetStepFanStatus,SetAutoFanStatus,SetNvThermalTarget", string.Join(",", lastFour), "recovery sends Normal plan");
        Check(c.State.LastMessage.Contains("Normal"), "state reports recovery");
    }

    private static void GuardLifecycle()
    {
        var fw = new FakeFirmware();
        var sensors = new FakeSensors(new SensorFrame { CpuTemp = 60, GpuTemp = 50 });
        using var c = Create(fw, sensors);
        c.Start(false);
        c.PollOnce();
        Check(c.RequestMode(FanMode.Curve), "Curve applies");
        Equal(40, c.State.EffectivePercent, "curve at 60 °C → 40 %");

        sensors.Frame = new SensorFrame { CpuTemp = 96, GpuTemp = 50 };
        var before = fw.Calls.Count;
        c.PollOnce();
        Check(!c.State.GuardActive, "one hot sample is not enough");
        c.PollOnce();
        Check(c.State.GuardActive, "second hot sample triggers guard");
        Equal(100, c.State.EffectivePercent, "guard effective 100");
        Equal(FanMode.Curve, c.State.Mode, "selected mode preserved while guard active");
        var guardCalls = fw.Calls.Skip(before).ToList();
        Check(guardCalls.Any(x => x.Method == "SetFixedFanSpeed" && Convert.ToInt32(x.Args["Data"]) == 229), "guard sends 229 raw");

        sensors.Frame = new SensorFrame { CpuTemp = 90, GpuTemp = 50 };
        for (var i = 0; i < 10; i++) c.PollOnce();
        Check(c.State.GuardActive, "still guarded above 85 °C");

        sensors.Frame = new SensorFrame { CpuTemp = 84, GpuTemp = 50 };
        before = fw.Calls.Count;
        for (var i = 0; i < 9; i++) c.PollOnce();
        Check(c.State.GuardActive, "nine cool samples not enough");
        c.PollOnce();
        Check(!c.State.GuardActive, "tenth cool sample releases guard");
        Equal(FanMode.Curve, c.State.Mode, "Curve remains selected after release");
        // At 84 °C the default curve rounds to 85 % → 194 raw.
        Equal(85, c.State.EffectivePercent, "curve re-applied at 84 °C");
        Check(fw.Calls.Skip(before).Any(x => x.Method == "SetFixedFanSpeed" && Convert.ToInt32(x.Args["Data"]) == 194), "Curve plan re-sent");
    }

    private static void CurveRamp()
    {
        var fw = new FakeFirmware();
        var sensors = new FakeSensors(new SensorFrame { CpuTemp = 60, GpuTemp = 50 });
        using var c = Create(fw, sensors);
        c.Start(false);
        c.PollOnce();
        c.RequestMode(FanMode.Curve);
        Equal(40, c.State.EffectivePercent, "initial curve 40%");
        c.PollOnce();
        Equal(40, c.State.EffectivePercent, "no change at same temp");

        var before = fw.Calls.Count;
        sensors.Frame = new SensorFrame { CpuTemp = 70, GpuTemp = 50 };
        c.PollOnce();
        Equal(50, c.State.EffectivePercent, "up immediate at 70 °C → 50 %");
        Equal(1, fw.Calls.Skip(before).Count(x => x.Method == "SetFixedFanSpeed"), "one up plan");

        before = fw.Calls.Count;
        sensors.Frame = new SensorFrame { CpuTemp = 60, GpuTemp = 50 };
        c.PollOnce();
        c.PollOnce();
        c.PollOnce();
        Check(!fw.Calls.Skip(before).Any(x => x.Method == "SetFixedFanSpeed"), "no down before 4 samples");
        Equal(50, c.State.EffectivePercent, "still 50");
        c.PollOnce();
        Equal(40, c.State.EffectivePercent, "down to 40 after 4 samples");
        Check(fw.Calls.Skip(before).Any(x => x.Method == "SetFixedFanSpeed" && Convert.ToInt32(x.Args["Data"]) == 91), "correct down raw 91");
        var countAfterDown = fw.Calls.Count;
        c.PollOnce();
        Equal(countAfterDown, fw.Calls.Count, "no extra writes when stable");
    }

    private static void CurveSensorLoss()
    {
        var fw = new FakeFirmware();
        var sensors = new FakeSensors(new SensorFrame { CpuTemp = 60, GpuTemp = 50 });
        using var c = Create(fw, sensors);
        c.Start(false);
        c.PollOnce();
        c.RequestMode(FanMode.Curve);

        sensors.Frame = new SensorFrame();
        var before = fw.Calls.Count;
        c.PollOnce();
        c.PollOnce();
        Check(!c.State.CurveFallback, "no fallback before 3 lost samples");
        c.PollOnce();
        Check(c.State.CurveFallback, "fallback flag set");
        Equal(FanMode.Curve, c.State.Mode, "user selection retained during fallback");
        Check(fw.Calls.Skip(before).TakeLast(4).All(x => x.Ok), "Normal fallback plan executed");
        Equal("SetFixedFanStatus,SetStepFanStatus,SetAutoFanStatus,SetNvThermalTarget",
            string.Join(",", fw.Calls.Skip(before).TakeLast(4).Select(x => x.Method)), "fallback plan is Normal");

        sensors.Frame = new SensorFrame { CpuTemp = 60, GpuTemp = 50 };
        c.PollOnce();
        Check(!c.State.CurveFallback, "curve resumes when sensors return");
        Equal(40, c.State.EffectivePercent, "curve re-applied after recovery");
        Check(c.Logs.Any(l => l.Message.Contains("reanudando")), "resume logged");
    }

    private static void GuardSensorLoss()
    {
        var fw = new FakeFirmware();
        var sensors = new FakeSensors(new SensorFrame { CpuTemp = 60, GpuTemp = 50 });
        using var c = Create(fw, sensors);
        c.Start(false);
        c.PollOnce();
        c.RequestMode(FanMode.Fixed, 60);
        sensors.Frame = new SensorFrame { CpuTemp = 96, GpuTemp = 50 };
        c.PollOnce();
        c.PollOnce();
        Check(c.State.GuardActive, "guard active");

        sensors.Frame = new SensorFrame();
        for (var i = 0; i < 14; i++) c.PollOnce();
        Check(c.State.GuardActive, "still guard before 15 lost samples");
        c.PollOnce();
        Check(!c.State.GuardActive, "guard cleared on sensor loss fallback");
        Equal(FanMode.Normal, c.State.Mode, "sensor-loss fallback selects Normal");
        Check(c.State.LastMessage.Contains("Normal"), "fallback reason recorded");
    }

    private static void TurboSkipsGuard()
    {
        var fw = new FakeFirmware();
        var sensors = new FakeSensors(new SensorFrame { CpuTemp = 50, GpuTemp = 45 });
        using var c = Create(fw, sensors);
        c.Start(false);
        c.PollOnce();
        c.RequestMode(FanMode.Turbo);
        sensors.Frame = new SensorFrame { CpuTemp = 99, GpuTemp = 90 };
        var before = fw.Calls.Count;
        for (var i = 0; i < 4; i++) c.PollOnce();
        Check(!c.State.GuardActive, "Turbo does not enter guard");
        Equal(before, fw.Calls.Count, "Turbo causes no repeated writes");
    }

    private static void ShutdownBehavior()
    {
        var fw = new FakeFirmware();
        var sensors = new FakeSensors(new SensorFrame { CpuTemp = 50, GpuTemp = 45 });
        var c = Create(fw, sensors);
        c.Start(false);
        c.PollOnce();
        c.RequestMode(FanMode.Fixed, 65);
        var before = fw.Calls.Count;
        c.Shutdown();
        var shutdownCalls = fw.Calls.Skip(before).ToList();
        Equal("SetFixedFanStatus,SetStepFanStatus,SetAutoFanStatus,SetNvThermalTarget",
            string.Join(",", shutdownCalls.Select(x => x.Method)), "shutdown restores Normal");
        Check(fw.Disposed && sensors.Disposed, "resources disposed");

        var fw2 = new FakeFirmware();
        var c2 = Create(fw2, new FakeSensors(new SensorFrame { CpuTemp = 50 }));
        c2.Start(false);
        c2.UpdateRestoreNormalOnExit(false);
        c2.RequestMode(FanMode.Fixed, 65);
        var before2 = fw2.Calls.Count;
        c2.Shutdown();
        Equal(before2, fw2.Calls.Count, "restore-on-exit disabled leaves mode untouched");
    }

    private static void CurveNeedsTemperature()
    {
        var fw = new FakeFirmware();
        var sensors = new FakeSensors(new SensorFrame());
        using var c = Create(fw, sensors);
        c.Start(false);
        c.PollOnce();
        Check(!c.RequestMode(FanMode.Curve), "Curve refused without temperature");
        Equal(FanMode.Normal, c.State.Mode, "mode stays Normal");
        Check(c.State.LastMessage.Contains("No hay temperatura"), "reason reported");
        sensors.Frame = new SensorFrame { CpuTemp = 70 };
        c.PollOnce();
        Check(c.RequestMode(FanMode.Curve), "Curve accepted once temperature exists");
        Equal(FanMode.Curve, c.State.Mode, "Curve active");
    }

    private static void HotkeyToggleCurve()
    {
        var fw = new FakeFirmware();
        var sensors = new FakeSensors(new SensorFrame { CpuTemp = 60, GpuTemp = 50 });
        using var c = Create(fw, sensors);
        c.Start(false);
        c.PollOnce();
        c.RequestMode(FanMode.Curve);
        Equal(40, c.State.EffectivePercent, "curve baseline 40%");

        sensors.Frame = new SensorFrame { CpuTemp = 96, GpuTemp = 50 };
        var before = fw.Calls.Count;
        var activated = c.ToggleMaxFanHotkey();
        Equal(HotkeyToggleOutcome.Activated, activated.Outcome, "first F1 activates");
        Check(c.State.HotkeyOverride, "override flag set");
        Equal(100, c.State.EffectivePercent, "100% while override");
        Equal(FanMode.Curve, c.State.Mode, "selected profile preserved during override");
        Check(activated.Message.Contains("100"), "activation message mentions 100%");
        Check(fw.Calls.Skip(before).Any(x => x.Method == "SetFixedFanSpeed" && Convert.ToInt32(x.Args["Data"]) == 229), "override sends raw 229");

        // Four very hot samples must neither trigger the guard nor move the curve.
        sensors.Frame = new SensorFrame { CpuTemp = 99, GpuTemp = 90 };
        before = fw.Calls.Count;
        for (var i = 0; i < 4; i++) c.PollOnce();
        Check(!c.State.GuardActive, "guard is paused during F1 override");
        Equal(before, fw.Calls.Count, "no curve/guard writes during F1 override");

        // Second press restores Curve using the current temperature.
        sensors.Frame = new SensorFrame { CpuTemp = 72, GpuTemp = 55 };
        c.PollOnce();
        before = fw.Calls.Count;
        var restored = c.ToggleMaxFanHotkey();
        Equal(HotkeyToggleOutcome.Restored, restored.Outcome, "second F1 restores");
        Check(!c.State.HotkeyOverride, "override flag cleared");
        Equal(FanMode.Curve, c.State.Mode, "Curve restored");
        Equal(55, c.State.EffectivePercent, "curve target recalculated at 72 °C (55%)");
        Check(fw.Calls.Skip(before).Any(x => x.Method == "SetFixedFanSpeed" && Convert.ToInt32(x.Args["Data"]) == 125), "restored curve plan uses raw 125");
        Check(c.Logs.Any(l => l.Message.StartsWith("Fn+F1: perfil Mi curva restaurado")), "restore logged");
    }

    private static void HotkeyToggleFixed()
    {
        var fw = new FakeFirmware();
        var sensors = new FakeSensors(new SensorFrame { CpuTemp = 55, GpuTemp = 50 });
        using var c = Create(fw, sensors);
        c.Start(false);
        c.PollOnce();
        Check(c.RequestMode(FanMode.Fixed, 65), "Manual 65 applies");
        var activated = c.ToggleMaxFanHotkey();
        Equal(HotkeyToggleOutcome.Activated, activated.Outcome, "F1 activates from Fixed");
        Check(c.State.HotkeyOverride, "override active");
        Equal(100, c.State.EffectivePercent, "100% in override");
        Equal(FanMode.Fixed, c.State.Mode, "Fixed selected mode kept");

        var before = fw.Calls.Count;
        var restored = c.ToggleMaxFanHotkey();
        Equal(HotkeyToggleOutcome.Restored, restored.Outcome, "F1 restores Fixed");
        Check(!c.State.HotkeyOverride, "override cleared");
        Equal(FanMode.Fixed, c.State.Mode, "Fixed active again");
        Equal(65, c.State.EffectivePercent, "Manual 65% restored");
        Check(fw.Calls.Skip(before).Any(x => x.Method == "SetFixedFanSpeed" && Convert.ToInt32(x.Args["Data"]) == 148), "restored Fixed raw 148");
    }

    private static void HotkeyNoOps()
    {
        var fw = new FakeFirmware();
        var sensors = new FakeSensors(new SensorFrame { CpuTemp = 55, GpuTemp = 50 });
        using var turbo = Create(fw, sensors);
        turbo.Start(false);
        turbo.PollOnce();
        turbo.RequestMode(FanMode.Turbo);
        var before = fw.Calls.Count;
        var noTurbo = turbo.ToggleMaxFanHotkey();
        Equal(HotkeyToggleOutcome.NoChange, noTurbo.Outcome, "Turbo F1 is a no-op");
        Check(!turbo.State.HotkeyOverride, "Turbo does not enter override");
        Equal(before, fw.Calls.Count, "Turbo no-op writes nothing");

        var fw2 = new FakeFirmware();
        var sensors2 = new FakeSensors(new SensorFrame { CpuTemp = 55, GpuTemp = 50 });
        using var guard = Create(fw2, sensors2);
        guard.Start(false);
        guard.PollOnce();
        guard.RequestMode(FanMode.Fixed, 60);
        sensors2.Frame = new SensorFrame { CpuTemp = 96, GpuTemp = 55 };
        guard.PollOnce();
        guard.PollOnce();
        Check(guard.State.GuardActive, "guard active");
        var before2 = fw2.Calls.Count;
        var noGuard = guard.ToggleMaxFanHotkey();
        Equal(HotkeyToggleOutcome.NoChange, noGuard.Outcome, "F1 with guard active is a no-op");
        Check(!guard.State.HotkeyOverride, "guard is not replaced by F1 override");
        Check(guard.State.GuardActive, "guard remains active");
        Equal(before2, fw2.Calls.Count, "guard no-op writes nothing");
    }

    private static void HotkeyCurveSensorLoss()
    {
        var fw = new FakeFirmware();
        var sensors = new FakeSensors(new SensorFrame { CpuTemp = 60, GpuTemp = 50 });
        using var c = Create(fw, sensors);
        c.Start(false);
        c.PollOnce();
        c.RequestMode(FanMode.Curve);
        Equal(HotkeyToggleOutcome.Activated, c.ToggleMaxFanHotkey().Outcome, "F1 activates from Curve");

        sensors.Frame = new SensorFrame();
        var before = fw.Calls.Count;
        c.PollOnce();
        var restored = c.ToggleMaxFanHotkey();
        Equal(HotkeyToggleOutcome.Restored, restored.Outcome, "restore falls back to Normal without temperature");
        Equal(FanMode.Normal, c.State.Mode, "Normal selected after sensor-loss restore");
        Check(!c.State.HotkeyOverride, "override cleared");
        Check(c.State.LastMessage.Contains("sin temperatura"), "reason mentions missing temperature");
        var tail = fw.Calls.Skip(before).TakeLast(4).Select(x => x.Method).ToList();
        Equal("SetFixedFanStatus,SetStepFanStatus,SetAutoFanStatus,SetNvThermalTarget", string.Join(",", tail), "Normal plan used for fallback");
    }

    private static void HotkeyShutdownRestoresNormal()
    {
        var fw = new FakeFirmware();
        var sensors = new FakeSensors(new SensorFrame { CpuTemp = 55, GpuTemp = 50 });
        var c = Create(fw, sensors, new AppSettings { RestoreNormalOnExit = false });
        c.Start(false);
        c.PollOnce();
        c.ToggleMaxFanHotkey();
        Check(c.State.HotkeyOverride, "override active before shutdown");
        var before = fw.Calls.Count;
        c.Shutdown();
        var tail = fw.Calls.Skip(before).TakeLast(4).Select(x => x.Method).ToList();
        Equal("SetFixedFanStatus,SetStepFanStatus,SetAutoFanStatus,SetNvThermalTarget", string.Join(",", tail), "temporary F1 always restores Normal on shutdown");
        Check(c.Logs.Any(l => l.Message.Contains("máximo temporal cancelado")), "forced restore is logged");
    }

    private static void HotkeyCancelledByMode()
    {
        var fw = new FakeFirmware();
        var sensors = new FakeSensors(new SensorFrame { CpuTemp = 55, GpuTemp = 50 });
        using var c = Create(fw, sensors);
        c.Start(false);
        c.PollOnce();
        c.ToggleMaxFanHotkey();
        Check(c.State.HotkeyOverride, "override active");
        Check(c.RequestMode(FanMode.Quiet), "Quiet applies while override active");
        Check(!c.State.HotkeyOverride, "UI mode cancels F1 override");
        Equal(FanMode.Quiet, c.State.Mode, "Quiet selected");
    }

    private static void AutoPowerProfiles()
    {
        var fw = new FakeFirmware();
        var sensors = new FakeSensors(new SensorFrame { CpuTemp = 55, GpuTemp = 50 });
        var status = new FakeSystemStatus { OnAc = true, Foreground = "explorer.exe" };
        var settings = new AppSettings
        {
            AutoProfilesEnabled = true,
            AcProfile = FanMode.Normal,
            BatteryProfile = FanMode.Quiet
        };
        using var c = Create(fw, sensors, settings, status);
        c.Start(false);
        c.PollOnce();
        Equal(FanMode.Normal, c.State.Mode, "AC startup keeps Normal");
        Equal(PowerLineStatus.Ac, c.State.PowerLine, "power state AC");

        status.OnAc = false;
        c.PollOnce();
        Equal(FanMode.Quiet, c.State.Mode, "unplug applies battery profile");
        Check(c.Logs.Any(l => l.Message.Contains("cambio a batería")), "battery transition logged");

        status.OnAc = true;
        c.PollOnce();
        Equal(FanMode.Normal, c.State.Mode, "plug applies AC profile");
        Check(c.State.ActiveGameRuleExecutable is null, "no game active");
    }

    private static void AutoGameRule()
    {
        var fw = new FakeFirmware();
        var sensors = new FakeSensors(new SensorFrame { CpuTemp = 55, GpuTemp = 50 });
        var status = new FakeSystemStatus { OnAc = true, Foreground = "explorer.exe" };
        var settings = new AppSettings
        {
            AutoProfilesEnabled = true,
            AcProfile = FanMode.Normal,
            BatteryProfile = FanMode.Quiet,
            GameRules = new() { new GameProfileRule { Executable = "game.exe", Mode = FanMode.Gaming } }
        };
        using var c = Create(fw, sensors, settings, status);
        c.Start(false);
        c.PollOnce();
        status.Foreground = "game.exe";
        c.PollOnce();
        Equal(FanMode.Gaming, c.State.Mode, "game rule applies Gaming");
        Equal("game.exe", c.State.ActiveGameRuleExecutable, "active game reported");
        Check(c.Logs.Any(l => l.Message.Contains("juego detectado: game.exe")), "game start logged");

        status.Foreground = "explorer.exe";
        c.PollOnce();
        Equal(FanMode.Normal, c.State.Mode, "game exit restores AC base profile");
        Check(c.State.ActiveGameRuleExecutable is null, "game cleared");
        Check(c.Logs.Any(l => l.Message.Contains("fin de game.exe")), "game exit logged");
    }

    private static void AutoGameManualOverride()
    {
        var fw = new FakeFirmware();
        var sensors = new FakeSensors(new SensorFrame { CpuTemp = 55, GpuTemp = 50 });
        var status = new FakeSystemStatus { OnAc = true, Foreground = "game.exe" };
        var settings = new AppSettings
        {
            AutoProfilesEnabled = true,
            AcProfile = FanMode.Normal,
            BatteryProfile = FanMode.Quiet,
            GameRules = new() { new GameProfileRule { Executable = "game.exe", Mode = FanMode.Gaming } }
        };
        using var c = Create(fw, sensors, settings, status);
        c.Start(false);
        c.PollOnce();
        Equal(FanMode.Gaming, c.State.Mode, "game rule applied");
        Check(c.RequestMode(FanMode.Quiet), "manual Quiet accepted during game");
        status.Foreground = "explorer.exe";
        c.PollOnce();
        Equal(FanMode.Quiet, c.State.Mode, "manual change is not reverted on game exit");
        Check(c.State.ActiveGameRuleExecutable is null, "game cleared after manual override");
    }

    private static void AutoPowerChangeDuringGame()
    {
        var fw = new FakeFirmware();
        var sensors = new FakeSensors(new SensorFrame { CpuTemp = 55, GpuTemp = 50 });
        var status = new FakeSystemStatus { OnAc = true, Foreground = "game.exe" };
        var settings = new AppSettings
        {
            AutoProfilesEnabled = true,
            AcProfile = FanMode.Normal,
            BatteryProfile = FanMode.Quiet,
            GameRules = new() { new GameProfileRule { Executable = "game.exe", Mode = FanMode.Gaming } }
        };
        using var c = Create(fw, sensors, settings, status);
        c.Start(false);
        c.PollOnce();
        Equal(FanMode.Gaming, c.State.Mode, "game active on AC");
        status.OnAc = false;
        c.PollOnce();
        Equal(FanMode.Gaming, c.State.Mode, "power change during game does not interrupt it");
        status.Foreground = "explorer.exe";
        c.PollOnce();
        Equal(FanMode.Quiet, c.State.Mode, "game exit uses current power base profile");
    }

    private static void AutoDisabled()
    {
        var fw = new FakeFirmware();
        var sensors = new FakeSensors(new SensorFrame { CpuTemp = 55, GpuTemp = 50 });
        var status = new FakeSystemStatus { OnAc = false, Foreground = "game.exe" };
        var settings = new AppSettings
        {
            AutoProfilesEnabled = false,
            AcProfile = FanMode.Normal,
            BatteryProfile = FanMode.Quiet,
            GameRules = new() { new GameProfileRule { Executable = "game.exe", Mode = FanMode.Gaming } }
        };
        using var c = Create(fw, sensors, settings, status);
        c.Start(false);
        c.PollOnce();
        Equal(FanMode.Normal, c.State.Mode, "disabled automation leaves Normal");
        Check(c.State.ActiveGameRuleExecutable is null, "no game tracked while disabled");

        c.UpdateAutomationSettings(true, FanMode.Normal, FanMode.Quiet,
            settings.GameRules, 0);
        c.PollOnce();
        Equal(FanMode.Gaming, c.State.Mode, "enabling automation applies current game rule");
    }

    private static void TemporaryMaxTimer()
    {
        var fw = new FakeFirmware();
        var sensors = new FakeSensors(new SensorFrame { CpuTemp = 55, GpuTemp = 50 });
        var settings = new AppSettings { HotkeyMaxDurationMinutes = 5 };
        using var c = Create(fw, sensors, settings);
        c.Start(false);
        c.PollOnce();
        Check(c.RequestMode(FanMode.Fixed, 65), "Fixed 65 applies");
        var activated = c.ToggleMaxFanHotkey();
        Equal(HotkeyToggleOutcome.Activated, activated.Outcome, "timed max activates");
        Check(c.State.TemporaryMaxUntil is DateTime, "deadline exposed");
        Check(c.State.TemporaryMaxUntil > DateTime.Now.AddMinutes(4), "deadline about 5 minutes away");
        Check(activated.Message.Contains("5 min"), "message mentions duration");

        string? expired = null;
        c.TemporaryMaxExpired += (_, message) => expired = message;
        typeof(ThermalController).GetField("_temporaryMaxUntil", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(c, DateTime.Now.AddSeconds(-1));
        c.PollOnce();
        Check(!c.State.HotkeyOverride, "override cleared at deadline");
        Equal(FanMode.Fixed, c.State.Mode, "previous mode restored at deadline");
        Equal(65, c.State.EffectivePercent, "previous percentage restored at deadline");
        Check(c.State.TemporaryMaxUntil is null, "deadline cleared");
        Check(expired is not null && expired.Contains("Máximo temporal finalizado"), "expiry event delivered");
    }

    private static void ThermalTestBasic()
    {
        var start = new DateTime(2026, 1, 1, 12, 0, 0);
        var state = new ThermalState { Mode = FanMode.Normal };
        var runner = new ThermalTestRunner();
        var status = runner.Start(new ThermalTestOptions { LoadDurationSeconds = 6, WarmupSeconds = 2, MaxCooldownSeconds = 10 },
            Snapshot(start, 60, 3500), state, start);
        Equal(ThermalTestPhase.Loading, status.Phase, "starts loading");
        status = runner.AddSample(Snapshot(start.AddSeconds(2), 70, 3500), state);
        status = runner.AddSample(Snapshot(start.AddSeconds(4), 80, 3500), state);
        status = runner.AddSample(Snapshot(start.AddSeconds(6), 85, 3500), state);
        Equal(ThermalTestPhase.Cooling, status.Phase, "enters cooling after load duration");
        status = runner.AddSample(Snapshot(start.AddSeconds(8), 70, 3400), state);
        Equal(ThermalTestPhase.Cooling, status.Phase, "still cooling above baseline + 5 °C");
        status = runner.AddSample(Snapshot(start.AddSeconds(10), 64, 3300), state);
        Equal(ThermalTestPhase.Completed, status.Phase, "completes when cooled");
        var result = status.Result!;
        Equal(60.0, result.StartCpuTemp, "starting temp");
        Equal(85.0, result.PeakCpuTemp, "peak temp");
        Equal(0.0, result.ThrottleSeconds, "no throttle");
        Equal(4.0, result.CooldownSeconds, "cooldown duration");
        Equal("Correcto", result.Verdict, "verdict for 85 °C");
        Check(result.FrequencyAvailable, "frequency available");
        Equal(6, result.Samples.Count, "all samples recorded");
    }

    private static void ThermalTestThrottling()
    {
        var start = new DateTime(2026, 1, 1, 12, 0, 0);
        var state = new ThermalState { Mode = FanMode.Normal };
        var runner = new ThermalTestRunner();
        runner.Start(new ThermalTestOptions { LoadDurationSeconds = 10, WarmupSeconds = 2, MaxCooldownSeconds = 10 },
            Snapshot(start, 60, 4000), state, start);
        runner.AddSample(Snapshot(start.AddSeconds(2), 92, 4000), state);
        runner.AddSample(Snapshot(start.AddSeconds(4), 93, 4100), state);
        runner.AddSample(Snapshot(start.AddSeconds(6), 94, 3600), state);
        runner.AddSample(Snapshot(start.AddSeconds(8), 95, 3400), state);
        var status = runner.AddSample(Snapshot(start.AddSeconds(10), 96, 3300), state);
        Equal(ThermalTestPhase.Cooling, status.Phase, "cooling after load");
        status = runner.AddSample(Snapshot(start.AddSeconds(12), 63, 3000), state);
        Equal(ThermalTestPhase.Completed, status.Phase, "completed");
        var result = status.Result!;
        Check(result.ThrottlingDetected, "throttling detected");
        Check(result.ThrottleSeconds >= 3.5, "throttle time accumulated");
        Equal("Revisar refrigeración", result.Verdict, "high temp/throttle verdict");
        Check(result.Samples.Any(s => s.Throttling), "throttle sample flagged");
    }

    private static void ThermalTestWithoutFrequency()
    {
        var start = new DateTime(2026, 1, 1, 12, 0, 0);
        var state = new ThermalState { Mode = FanMode.Normal };
        var runner = new ThermalTestRunner();
        runner.Start(new ThermalTestOptions { LoadDurationSeconds = 6, WarmupSeconds = 2 },
            Snapshot(start, 60, null), state, start);
        runner.AddSample(Snapshot(start.AddSeconds(2), 70, null), state);
        runner.AddSample(Snapshot(start.AddSeconds(4), 80, null), state);
        runner.AddSample(Snapshot(start.AddSeconds(6), 85, null), state);
        var status = runner.AddSample(Snapshot(start.AddSeconds(8), 63, null), state);
        var result = status.Result!;
        Check(!result.FrequencyAvailable, "frequency marked unavailable");
        Equal(0.0, result.ThrottleSeconds, "no invented throttling");
        Check(result.Notes.Contains("frecuencia"), "note explains missing frequency");
    }

    private static void ThermalTestCsvExport()
    {
        var start = new DateTime(2026, 1, 1, 12, 0, 0);
        var state = new ThermalState { Mode = FanMode.Normal };
        var runner = new ThermalTestRunner();
        runner.Start(new ThermalTestOptions { LoadDurationSeconds = 4, WarmupSeconds = 2 },
            Snapshot(start, 60, 3500), state, start);
        runner.AddSample(Snapshot(start.AddSeconds(2), 70, 3500), state);
        runner.AddSample(Snapshot(start.AddSeconds(4), 80, 3500), state);
        var status = runner.AddSample(Snapshot(start.AddSeconds(6), 63, 3000), state);
        var csv = ThermalTestCsv.Build(status.Result!);
        Check(csv.Contains("# Perfil;"), "CSV metadata header");
        Check(csv.Contains("# Veredicto;"), "CSV verdict");
        Check(csv.Contains("tiempo_s;fase;cpu_c;gpu_c;frecuencia_mhz;rpm_cpu;rpm_gpu;carga_cpu_pct;guardian;limitacion_termica"), "CSV columns");
        Check(csv.Contains(";Carga;"), "CSV loading rows");
        Check(csv.Contains(";Enfriamiento;"), "CSV cooling rows");
        Check(csv.Split('\n').Length > 20, "CSV includes samples");
    }

    private static void ThermalTestControllerGuard()
    {
        var fw = new FakeFirmware();
        var sensors = new FakeSensors(new SensorFrame { CpuTemp = 55, GpuTemp = 50, CpuCurrentMhz = 3500 });
        using var c = Create(fw, sensors);
        c.Start(false);
        c.PollOnce();
        Check(c.StartThermalTest(30, out var message), "test starts: " + message);
        Check(c.State.ThermalTestActive, "state reports active test");
        Check(!c.RequestMode(FanMode.Quiet), "profile changes blocked during test");
        Equal(FanMode.Normal, c.State.Mode, "mode unchanged");
        var f1 = c.ToggleMaxFanHotkey();
        Equal(HotkeyToggleOutcome.NoChange, f1.Outcome, "F1 blocked during test");
        Check(!c.State.HotkeyOverride, "no override during test");
        c.PollOnce();
        Equal(ThermalTestPhase.Loading, c.GetThermalTestStatus().Phase, "sample added while loading");
        c.StopThermalTest();
        Check(!c.State.ThermalTestActive, "test stopped");
        Check(c.CurrentThermalTestResult?.Verdict == "Cancelado", "cancelled result retained");
        Check(c.RequestMode(FanMode.Quiet), "profiles allowed after stopping test");
    }

    private static double CalibrationPlant(int loadPercent, int fanPercent) =>
        60.0 + 0.25 * loadPercent - 0.20 * (fanPercent - 30);

    private static void CurveCalibrationStages()
    {
        var runner = new CurveCalibrationRunner();
        var options = new CurveCalibrationOptions
        {
            TargetTemperatureC = 80,
            LoadSteps = new[] { 25, 50, 75, 100 },
            SecondsPerStage = 20,
            ToleranceC = 2,
            FanChangeIntervalSeconds = 4,
            MinStageSecondsForDecrease = 8
        };
        var now = new DateTime(2026, 1, 1, 12, 0, 0);
        var fan = 50;
        var status = runner.Start(options, CalibrationPlant(25, fan), 50, fan, now, FanMath.DefaultCurve());
        var guard = 0;
        while (status.IsActive && guard++ < 100)
        {
            now = now.AddSeconds(2);
            status = runner.AddSample(now, CalibrationPlant(status.CurrentLoadPercent, fan), 55);
            fan = status.FanPercent;
        }

        Check(status.Phase == CurveCalibrationPhase.Completed, "el benchmark debe completarse");
        var result = status.Result!;
        Equal(4, result.Stages.Count, "cuatro fases");
        Check(result.Stages.All(s => s.Met), "todas las fases dentro del objetivo");
        Check(result.Stages[0].FanPercent < 50, "baja la velocidad en la fase fría");
        Check(result.Stages[^1].FanPercent > result.Stages[0].FanPercent,
            "sube la velocidad al subir la carga");
        Check(result.Stages[^1].TemperatureC is double last && last <= 82.0,
            "la última fase cumple la tolerancia");
        Check(result.FinalCurve.Count is >= 2 and <= 8, "curva dentro del rango 2–8");
        Check(result.TargetReached, "objetivo alcanzado");
        for (var i = 1; i < result.FinalCurve.Count; i++)
        {
            Check(result.FinalCurve[i].Temperature > result.FinalCurve[i - 1].Temperature,
                "temperaturas crecientes");
            Check(result.FinalCurve[i].Percent >= result.FinalCurve[i - 1].Percent,
                "velocidades no decrecientes");
        }
        Check(result.Notes.Contains("CPU") && result.Notes.Contains("GPU"),
            "las notas mencionan CPU y GPU");
    }

    private static void CurveCalibrationGpu()
    {
        var runner = new CurveCalibrationRunner();
        var options = new CurveCalibrationOptions
        {
            TargetTemperatureC = 80,
            LoadSteps = new[] { 100 },
            SecondsPerStage = 20,
            ToleranceC = 2
        };
        static double GpuTemp(int fan) => 64.0 + 0.25 * 100.0 - 0.20 * (fan - 30);
        var now = new DateTime(2026, 1, 1, 12, 0, 0);
        var fan = 50;
        var status = runner.Start(options, 60, GpuTemp(fan), fan, now);
        var guard = 0;
        while (status.IsActive && guard++ < 100)
        {
            now = now.AddSeconds(2);
            status = runner.AddSample(now, 60, GpuTemp(fan));
            fan = status.FanPercent;
        }

        Check(status.Phase == CurveCalibrationPhase.Completed, "completa con GPU caliente");
        var result = status.Result!;
        Equal(1, result.Stages.Count, "una fase");
        Check(result.Stages[0].FanPercent > 50, "la GPU obliga a subir el ventilador");
        Check(result.PeakGpuTempC is >= 84.0, "se registra el pico de GPU");
        Check(result.GpuDominantSamples > 0, "se contabilizan muestras dominadas por GPU");
        Check(result.FinalCurve.Count >= 2, "se construye la curva con la temperatura de GPU");
    }

    private static void CurveCalibrationAbort()
    {
        var runner = new CurveCalibrationRunner();
        var options = new CurveCalibrationOptions
        {
            TargetTemperatureC = 80,
            LoadSteps = new[] { 100 },
            SecondsPerStage = 20,
            HardAbortTemperatureC = 90
        };
        var now = new DateTime(2026, 1, 1, 12, 0, 0);
        var status = runner.Start(options, 85, 60, 50, now);
        status = runner.AddSample(now.AddSeconds(2), 95, 60);
        Equal(CurveCalibrationPhase.Failed, status.Phase, "aborta por temperatura");
        var result = status.Result!;
        Check(!result.TargetReached, "no marca objetivo alcanzado");
        Equal(0, result.FinalCurve.Count, "no propone curva");
        Check(result.Notes.Contains("límite de seguridad"), "explica el límite de seguridad");
        Check(result.Stages.Any(s => !s.Met), "deja constancia de la fase incumplida");
    }

    private static void CurveCalibrationCancelAndMissing()
    {
        var options = new CurveCalibrationOptions
        {
            TargetTemperatureC = 80,
            LoadSteps = new[] { 100 },
            SecondsPerStage = 20
        };
        var now = new DateTime(2026, 1, 1, 12, 0, 0);
        var runner = new CurveCalibrationRunner();
        var status = runner.Start(options, 70, 60, 50, now);
        status = runner.AddSample(now.AddSeconds(2), 70, 60);
        status = runner.Cancel(now.AddSeconds(4));
        Equal(CurveCalibrationPhase.Cancelled, status.Phase, "cancelado");
        Check(status.Result is { TargetReached: false }, "cancelar no alcanza objetivo");
        Equal(0, status.Result!.FinalCurve.Count, "cancelar no construye curva");

        var runnerMissing = new CurveCalibrationRunner();
        var missing = runnerMissing.Start(options, null, null, 50, now);
        missing = runnerMissing.AddSample(now.AddSeconds(2), null, null);
        missing = runnerMissing.AddSample(now.AddSeconds(4), null, null);
        Equal(CurveCalibrationPhase.Failed, missing.Phase, "sin temperatura falla");
        Equal(0, missing.Result!.FinalCurve.Count, "sin lectura no hay curva");
    }

    private static void CurveCalibrationCurveBuilder()
    {
        var options = new CurveCalibrationOptions { TargetTemperatureC = 80 };
        var stages = new[]
        {
            new CurveCalibrationStageResult { LoadPercent = 25, FanPercent = 35, TemperatureC = 68, Met = true },
            new CurveCalibrationStageResult { LoadPercent = 50, FanPercent = 45, TemperatureC = 60, Met = true },
            new CurveCalibrationStageResult { LoadPercent = 75, FanPercent = 40, TemperatureC = 68, Met = true },
            new CurveCalibrationStageResult { LoadPercent = 100, FanPercent = 60, TemperatureC = 80, Met = true }
        };
        var curve = CurveCalibrationRunner.BuildOptimalCurve(options, stages);
        Check(curve is not null, "la curva se construye");
        Equal(5, curve!.Count, "ancla inferior, medidas y rampa final");
        Equal(40, curve[0].Temperature, "ancla silenciosa");
        Equal(30, curve[0].Percent, "ancla al 30 %");
        Equal(45, curve[1].Percent, "la velocidad del punto frío se conserva");
        Equal(45, curve[2].Percent, "se aplica monotonicidad al duplicado");
        Equal(60, curve[3].Percent, "velocidad medida a 80 °C");
        Equal(100, curve[^1].Percent, "rampa final al 100 %");
        Check(FanMath.Interpolate(curve, 80) >= 60, "a 80 °C da al menos la velocidad medida");

        var unmet = new[]
        {
            new CurveCalibrationStageResult { LoadPercent = 100, FanPercent = 100, TemperatureC = 95, Met = false }
        };
        Check(CurveCalibrationRunner.BuildOptimalCurve(options, unmet) is null,
            "sin fases cumplidas no se inventa una curva");
    }

    private static void CurveCalibrationControllerBlock()
    {
        var fw = new FakeFirmware();
        var sensors = new FakeSensors(new SensorFrame { CpuTemp = 70, GpuTemp = 60 });
        var status = new FakeSystemStatus { OnAc = true };
        var now = new DateTime(2026, 1, 1, 12, 0, 0);
        using var c = Create(fw, sensors, new AppSettings(), status, () => now);
        c.Start(false);
        c.PollOnce();
        Equal(FanMode.Normal, c.State.Mode, "modo inicial Normal");
        var curveBefore = c.SnapshotSettings().Curve;
        var options = new CurveCalibrationOptions
        {
            TargetTemperatureC = 80,
            LoadSteps = new[] { 25, 50, 75, 100 },
            SecondsPerStage = 5,
            MaxExtensionSeconds = 0
        };
        Check(c.StartCurveCalibration(options, out var message), "inicia: " + message);
        Check(c.IsCurveCalibrationActive && c.State.CurveCalibrationActive, "estado activo");
        Check(!c.RequestMode(FanMode.Fixed, 55), "bloquea cambios de perfil");
        Equal(HotkeyToggleOutcome.NoChange, c.ToggleMaxFanHotkey().Outcome, "bloquea Fn+F1");
        Check(!c.StartThermalTest(30, out _), "bloquea el test térmico");
        c.UpdateGuard(false, 80);
        Check(c.SnapshotSettings().GuardEnabled, "bloquea desactivar el guardián");
        Equal(93, c.SnapshotSettings().GuardThreshold, "mantiene el umbral del guardián");

        status.OnAc = false;
        now = now.AddSeconds(2);
        c.PollOnce();
        Equal(FanMode.Normal, c.State.Mode, "la automatización no aplica batería durante la calibración");

        c.StopCurveCalibration();
        Check(!c.IsCurveCalibrationActive && !c.State.CurveCalibrationActive, "calibración cancelada");
        Equal(FanMode.Normal, c.State.Mode, "restaura el perfil anterior");
        Equal(CurveCalibrationPhase.Cancelled, c.CurrentCurveCalibrationResult!.Phase, "resultado cancelado");
        Equal(0, c.CurrentCurveCalibrationResult!.FinalCurve.Count, "cancelar no aplica curva");
        Check(SameCurve(curveBefore, c.SnapshotSettings().Curve), "la curva guardada queda intacta");
        Check(c.RequestMode(FanMode.Quiet), "se puede cambiar de perfil tras cancelar");
    }

    private static void CurveCalibrationControllerSuccess()
    {
        var fw = new FakeFirmware();
        var sensors = new FakeSensors(new SensorFrame { CpuTemp = 78, GpuTemp = 60 });
        var now = new DateTime(2026, 1, 1, 12, 0, 0);
        using var c = Create(fw, sensors, new AppSettings(), new FakeSystemStatus(), () => now);
        c.Start(false);
        c.PollOnce();
        var defaultCurve = c.SnapshotSettings().Curve;
        CurveCalibrationStatus? last = null;
        c.CurveCalibrationUpdated += s => last = s;
        var options = new CurveCalibrationOptions
        {
            TargetTemperatureC = 80,
            LoadSteps = new[] { 25, 50, 75, 100 },
            SecondsPerStage = 5,
            MaxExtensionSeconds = 0
        };
        Check(c.StartCurveCalibration(options, out var message), "inicia: " + message);
        for (var i = 0; i < 60 && c.IsCurveCalibrationActive; i++)
        {
            now = now.AddSeconds(2);
            sensors.Frame = new SensorFrame { CpuTemp = 78, GpuTemp = 60, Fan1Rpm = 2500 };
            c.PollOnce();
        }

        Check(!c.IsCurveCalibrationActive, "la calibración termina");
        var result = c.CurrentCurveCalibrationResult!;
        Equal(CurveCalibrationPhase.Completed, result.Phase, "calibración completada");
        Check(result.TargetReached, "objetivo alcanzado");
        Equal(FanMode.Curve, c.State.Mode, "aplica Mi curva");
        Check(SameCurve(c.SnapshotSettings().Curve, result.FinalCurve), "la curva queda guardada");
        Check(!SameCurve(defaultCurve, result.FinalCurve), "la curva cambia respecto a la anterior");
        Check(last is not null && last.Phase == CurveCalibrationPhase.Completed, "emite el estado final");
        Check(SameCurve(result.PreviousCurve, defaultCurve), "recuerda la curva anterior");
        Equal(HotkeyToggleOutcome.Activated, c.ToggleMaxFanHotkey().Outcome, "Fn+F1 disponible tras calibrar");
    }

    private static void CurveCalibrationValidation()
    {
        var fw = new FakeFirmware();
        var sensors = new FakeSensors(new SensorFrame { CpuTemp = 70, GpuTemp = 60 });
        var now = new DateTime(2026, 1, 1, 12, 0, 0);
        using var c = Create(fw, sensors, new AppSettings { GuardThreshold = 80 },
            new FakeSystemStatus(), () => now);
        c.Start(false);
        c.PollOnce();
        var tooClose = new CurveCalibrationOptions
        {
            TargetTemperatureC = 80,
            LoadSteps = new[] { 100 },
            SecondsPerStage = 5
        };
        Check(!c.StartCurveCalibration(tooClose, out var message), "rechaza un objetivo pegado al guardián");
        Check(message.Contains("3 °C"), "explica el margen al guardián: " + message);
        Check(!c.IsCurveCalibrationActive, "no queda una calibración activa");

        var outOfRange = new CurveCalibrationOptions
        {
            TargetTemperatureC = 90,
            LoadSteps = new[] { 100 },
            SecondsPerStage = 5
        };
        Check(!c.StartCurveCalibration(outOfRange, out var message2), "rechaza un objetivo fuera de rango");
        Check(message2.Contains("70 y 85"), "explica el rango válido: " + message2);
    }

    private static void CurveCalibrationControllerAbort()
    {
        var fw = new FakeFirmware();
        var sensors = new FakeSensors(new SensorFrame { CpuTemp = 70, GpuTemp = 60 });
        var now = new DateTime(2026, 1, 1, 12, 0, 0);
        using var c = Create(fw, sensors, new AppSettings(), new FakeSystemStatus(), () => now);
        c.Start(false);
        c.PollOnce();
        Check(c.RequestMode(FanMode.Quiet), "parte de Silencioso");
        var before = c.SnapshotSettings().Curve;
        var options = new CurveCalibrationOptions
        {
            TargetTemperatureC = 80,
            LoadSteps = new[] { 100 },
            SecondsPerStage = 5,
            HardAbortTemperatureC = 90
        };
        Check(c.StartCurveCalibration(options, out var message), "inicia: " + message);
        now = now.AddSeconds(2);
        sensors.Frame = new SensorFrame { CpuTemp = 95, GpuTemp = 60 };
        c.PollOnce();
        Check(!c.IsCurveCalibrationActive, "aborta la calibración");
        Equal(FanMode.Normal, c.State.Mode, "vuelve a Normal por seguridad");
        var result = c.CurrentCurveCalibrationResult!;
        Equal(CurveCalibrationPhase.Failed, result.Phase, "resultado fallido");
        Check(result.Notes.Contains("límite de seguridad"), "registra el motivo de seguridad");
        Check(SameCurve(before, c.SnapshotSettings().Curve), "no sobrescribe la curva");
    }

    private static bool SameCurve(IEnumerable<CurvePoint> left, IEnumerable<CurvePoint> right)
    {
        var a = left.ToList();
        var b = right.ToList();
        if (a.Count != b.Count) return false;
        for (var i = 0; i < a.Count; i++)
            if (a[i].Temperature != b[i].Temperature || a[i].Percent != b[i].Percent) return false;
        return true;
    }

    private static void ThermalLogCsvFormat()
    {
        Equal(17, ThermalLogCsv.Header.Split(';').Length, "columnas de la cabecera");
        var frame = new SensorFrame
        {
            CpuTemp = 61.5,
            GpuTemp = 55.0,
            Fan1Rpm = 2450,
            Fan2Rpm = 2380,
            CpuLoad = 12.5,
            CpuCurrentMhz = 2800,
            CpuMaxMhz = 3000,
            Source = "WMI; NVAPI"
        };
        var state = new ThermalState
        {
            Mode = FanMode.Quiet,
            PowerLine = PowerLineStatus.Ac,
            CommandedPercent = 40,
            GuardEnabled = true,
            GuardThreshold = 93,
            FirmwareAvailable = true
        };
        var row = ThermalLogCsv.BuildRow(new DateTime(2026, 1, 2, 3, 4, 5), frame, state);
        Check(row.StartsWith("2026-01-02 03:04:05;"), "fecha y hora al principio");
        Check(row.Contains(";Silencioso;40;No;No;No;No;Corriente;"), "perfil, salida y estado");
        Check(row.EndsWith(";\"WMI; NVAPI\""), "fuente escapada con punto y coma");
    }

    private static void WindowsPowerMapping()
    {
        Equal(WindowsPowerMode.BestEfficiency, WindowsPowerLink.ForProfile(FanMode.Quiet), "Silencioso");
        Equal(WindowsPowerMode.BestPerformance, WindowsPowerLink.ForProfile(FanMode.Gaming), "Gaming");
        Equal(WindowsPowerMode.BestPerformance, WindowsPowerLink.ForProfile(FanMode.Turbo), "Turbo");
        foreach (var mode in new[] { FanMode.Normal, FanMode.Fixed, FanMode.CappedAuto, FanMode.Curve })
            Equal(WindowsPowerMode.Balanced, WindowsPowerLink.ForProfile(mode), mode.ToString());
        Equal("Mejor eficiencia", WindowsPowerLink.Label(WindowsPowerMode.BestEfficiency), "etiqueta eficiencia");
        Equal("Equilibrado", WindowsPowerLink.Label(WindowsPowerMode.Balanced), "etiqueta equilibrado");
        Equal("Mejor rendimiento", WindowsPowerLink.Label(WindowsPowerMode.BestPerformance), "etiqueta rendimiento");
    }

    private static SensorSnapshot Snapshot(DateTime timestamp, double? cpuTemp, double? frequency) => new()
    {
        Timestamp = timestamp,
        Frame = new SensorFrame
        {
            CpuTemp = cpuTemp,
            CpuCurrentMhz = frequency,
            Fan1Rpm = 2500
        }
    };

    private static ThermalController Create(FakeFirmware fw, FakeSensors sensors, AppSettings? settings = null,
        ISystemStatusProvider? systemStatus = null, Func<DateTime>? clock = null)
    {
        settings ??= new AppSettings();
        return new ThermalController(fw, sensors, settings, TimeSpan.FromMilliseconds(10), 60, systemStatus, clock);
    }

    private static string Methods(IEnumerable<FirmwareCall> calls) => string.Join(",", calls.Select(c => c.Method));

    private static void UpdateManifestAndVersion()
    {
        var installerBytes = Encoding.UTF8.GetBytes("contenido del instalador de prueba");
        var manifest = UpdateManifestParser.Parse(BuildUpdateManifestJson("2.0.0", installerBytes));
        Equal("2.0.0", manifest.VersionText, "versión del manifiesto");
        Equal("v2.0.0", manifest.Tag, "etiqueta del manifiesto");
        Equal("stable", manifest.Channel, "canal estable");
        Equal(UpdateProtocol.AppId, manifest.AppId, "appId");
        Equal((long)installerBytes.Length, manifest.Installer.Size, "tamaño del instalador");
        Equal(Convert.ToHexString(SHA256.HashData(installerBytes)).ToLowerInvariant(),
            manifest.Installer.Sha256, "SHA-256 del instalador");
        Equal("https://github.com/" + UpdateProtocol.Repository +
              "/releases/download/v2.0.0/Aorus15GThermal-Setup-2.0.0.exe",
            manifest.Installer.Url, "URL del instalador");

        Check(UpdateProtocol.IsNewer(new Version(2, 0, 0), new Version(1, 9, 9)), "2.0.0 > 1.9.9");
        Check(UpdateProtocol.IsNewer(new Version(1, 10, 0), new Version(1, 9, 9)), "1.10.0 > 1.9.9");
        Check(UpdateProtocol.IsNewer(new Version(1, 5, 10), new Version(1, 5, 9)), "1.5.10 > 1.5.9");
        Check(!UpdateProtocol.IsNewer(new Version(1, 9, 9), new Version(1, 10, 0)), "1.9.9 no es mayor que 1.10.0");
        Equal(0, UpdateProtocol.CompareVersions(new Version(1, 5, 0, 0), new Version(1, 5, 0)),
            "1.5.0.0 equivale a 1.5.0");
        Equal("1.5.0", UpdateProtocol.VersionText(new Version(1, 5, 0, 7)), "versión de visualización");
        Check(UpdateProtocol.IsAllowedGitHubUri(new Uri(
            "https://release-assets.githubusercontent.com/github-production-release-asset/x")),
            "CDN de descargas de GitHub permitido");
        Check(!UpdateProtocol.IsAllowedGitHubUri(new Uri("https://github.com.evil.example/x")),
            "host parecido a GitHub rechazado");
        Check(!UpdateProtocol.IsAllowedGitHubUri(new Uri("http://github.com/x")),
            "HTTP rechazado");
    }

    private static void UpdateManifestRejectsInvalid()
    {
        var bytes = Encoding.UTF8.GetBytes("instalador");
        var json = BuildUpdateManifestJson("2.0.0", bytes);

        void Reject(Action<JsonObject> mutate, string label)
        {
            var bad = JsonNode.Parse(json)!.AsObject();
            mutate(bad);
            try
            {
                UpdateManifestParser.Parse(bad.ToJsonString());
            }
            catch (UpdateException)
            {
                return;
            }
            throw new Exception("Se aceptó un manifiesto inválido: " + label);
        }

        Reject(m => m["schemaVersion"] = 2, "schemaVersion 2");
        Reject(m => m["appId"] = "OtraAplicacion", "appId ajeno");
        Reject(m => m["channel"] = "beta", "canal no soportado");
        Reject(m => m["version"] = "2.0", "versión sin parche");
        Reject(m => m["version"] = "2.0.0-beta", "versión preliminar");
        Reject(m => m["tag"] = "v2.0.1", "etiqueta que no coincide");
        Reject(m => m["releasePage"] = "https://github.com/otro/repo/releases/tag/v2.0.0", "página ajena");
        Reject(m => m["publishedAt"] = "2026-12-31", "fecha sin formato UTC");
        Reject(m => m["assets"]!.AsObject().Remove("installer"), "falta el instalador");
        Reject(m => m["assets"]!["portableZip"]!.AsObject().Remove("sha256"), "activo sin hash");
        Reject(m => m["assets"]!["installer"]!["sha256"] = new string('A', 64), "SHA-256 en mayúsculas");
        Reject(m => m["assets"]!["installer"]!["sha256"] = "1234", "SHA-256 corto");
        Reject(m => m["assets"]!["installer"]!["fileName"] = "../malo.exe", "nombre con ruta");
        Reject(m => m["assets"]!["installer"]!["fileName"] = "Aorus15GThermal-Setup-2.0.1.exe",
            "nombre de otra versión");
        Reject(m => m["assets"]!["installer"]!["url"] = "https://evil.example/instalador.exe",
            "URL ajena");
        Reject(m => m["assets"]!["installer"]!["url"] = "http://github.com/" +
            UpdateProtocol.Repository + "/releases/download/v2.0.0/Aorus15GThermal-Setup-2.0.0.exe",
            "URL HTTP");
        Reject(m => m["assets"]!["installer"]!["size"] = 0, "tamaño cero");
        Reject(m => m["assets"]!["installer"]!["size"] = UpdateProtocol.MaxAssetBytes + 1,
            "tamaño excesivo");

        var malformedRejected = false;
        try
        {
            UpdateManifestParser.Parse("{");
        }
        catch (UpdateException)
        {
            malformedRejected = true;
        }
        Check(malformedRejected, "JSON truncado rechazado");
    }

    private static void UpdateDownloadValid()
    {
        var bytes = new byte[300_000];
        new Random(1234).NextBytes(bytes);
        var manifest = UpdateManifestParser.Parse(BuildUpdateManifestJson("2.0.0", bytes));
        var handler = new FakeHttpHandler(request =>
        {
            if (request.Method == HttpMethod.Get && request.RequestUri == new Uri(manifest.Installer.Url))
                return BytesResponse(bytes, "application/octet-stream");
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });
        var directory = Path.Combine(Path.GetTempPath(), "Aorus15GThermalTests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, manifest.Installer.FileName);
            var progress = new ProgressCollector<UpdateDownloadProgress>();
            using var client = new HttpClient(handler);
            var downloader = new UpdateDownloader(client);
            downloader.DownloadAsync(manifest, path, progress).GetAwaiter().GetResult();

            Check(File.Exists(path), "instalador descargado");
            Equal((long)bytes.Length, new FileInfo(path).Length, "tamaño descargado");
            Check(File.ReadAllBytes(path).SequenceEqual(bytes), "contenido descargado intacto");
            Check(!File.Exists(path + ".part"), "no queda archivo .part");
            Check(progress.Values.Count > 0, "se reportó progreso");
            Equal((long)bytes.Length, progress.Values[^1].TotalBytes, "total informado");
            Equal((long)bytes.Length, progress.Values[^1].BytesReceived, "bytes finales informados");
            Equal(1d, progress.Values[^1].Fraction, "fracción final");
            Check(handler.UserAgents.All(v => v.Contains("Aorus15GThermal-Updater", StringComparison.Ordinal)),
                "User-Agent identificable");

            Check(UpdateDownloader.VerifyFileAsync(
                path, manifest.Installer.Size, manifest.Installer.Sha256).GetAwaiter().GetResult(),
                "el archivo verificado pasa la comprobación");
            var corrupted = File.ReadAllBytes(path);
            corrupted[0] ^= 0x5A;
            File.WriteAllBytes(path, corrupted);
            Check(!UpdateDownloader.VerifyFileAsync(
                path, manifest.Installer.Size, manifest.Installer.Sha256).GetAwaiter().GetResult(),
                "un archivo alterado no pasa la comprobación");
        }
        finally
        {
            try { Directory.Delete(directory, recursive: true); } catch { }
        }
    }

    private static void UpdateDownloadRejectsInvalid()
    {
        var bytes = new byte[50_000];
        new Random(5678).NextBytes(bytes);
        var validJson = BuildUpdateManifestJson("2.0.0", bytes);

        void ExpectFailure(string manifestJson, Func<HttpResponseMessage> response, string label)
        {
            var manifest = UpdateManifestParser.Parse(manifestJson);
            var directory = Path.Combine(
                Path.GetTempPath(), "Aorus15GThermalTests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                var path = Path.Combine(directory, manifest.Installer.FileName);
                var handler = new FakeHttpHandler(_ => response());
                using var client = new HttpClient(handler);
                var downloader = new UpdateDownloader(client);
                var rejected = false;
                try
                {
                    downloader.DownloadAsync(manifest, path).GetAwaiter().GetResult();
                }
                catch (UpdateException)
                {
                    rejected = true;
                }
                Check(rejected, label + ": debía rechazarse");
                Check(!File.Exists(path), label + ": no debe quedar archivo final");
                Check(!File.Exists(path + ".part"), label + ": no debe quedar .part");
            }
            finally
            {
                try { Directory.Delete(directory, recursive: true); } catch { }
            }
        }

        var wrongHash = JsonNode.Parse(validJson)!.AsObject();
        wrongHash["assets"]!["installer"]!["sha256"] = new string('0', 64);
        ExpectFailure(wrongHash.ToJsonString(), () => BytesResponse(bytes, "application/octet-stream"),
            "hash incorrecto");

        var wrongLength = JsonNode.Parse(validJson)!.AsObject();
        ExpectFailure(wrongLength.ToJsonString(), () =>
        {
            var content = new ByteArrayContent(bytes);
            content.Headers.ContentLength = bytes.Length + 1;
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
        }, "Content-Length incorrecto");

        var shorterManifest = JsonNode.Parse(validJson)!.AsObject();
        shorterManifest["assets"]!["installer"]!["size"] = (long)bytes.Length - 1;
        ExpectFailure(shorterManifest.ToJsonString(), () =>
        {
            var content = new StreamContent(new MemoryStream(bytes));
            var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
            response.Content.Headers.ContentLength = null;
            return response;
        }, "servidor envía más bytes de los declarados");
    }

    private static void UpdateFeedClientBehavior()
    {
        var bytes = Encoding.UTF8.GetBytes("instalador");
        var json = BuildUpdateManifestJson("2.0.0", bytes);
        var redirectTarget = "https://release-assets.githubusercontent.com/github-production-release-asset/prueba";
        var handler = new FakeHttpHandler(request =>
        {
            if (request.RequestUri!.AbsoluteUri == UpdateProtocol.FeedUrl)
                return new HttpResponseMessage(HttpStatusCode.Found)
                {
                    Headers = { Location = new Uri(redirectTarget) }
                };
            if (request.RequestUri.AbsoluteUri == redirectTarget)
                return BytesResponse(Encoding.UTF8.GetBytes(json), "application/json");
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });
        using (var client = new HttpClient(handler))
        {
            var feed = new UpdateFeedClient(client, timeout: TimeSpan.FromSeconds(2));
            var manifest = feed.GetManifestAsync().GetAwaiter().GetResult();
            Equal("2.0.0", manifest.VersionText, "manifiesto tras redirección");
            Equal(2, handler.RequestUris.Count, "dos peticiones: feed y CDN");
            Check(handler.UserAgents.Count == 2 &&
                  handler.UserAgents.All(v => v.Contains("Aorus15GThermal-Updater", StringComparison.Ordinal)),
                "User-Agent en todas las peticiones");
            Check(handler.Accepts.All(v => v.Contains("application/json", StringComparison.Ordinal)),
                "Accept JSON en las peticiones");
        }

        var badHost = new FakeHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.Found)
        {
            Headers = { Location = new Uri("https://evil.example/update.json") }
        });
        using (var client = new HttpClient(badHost))
        {
            var feed = new UpdateFeedClient(client, timeout: TimeSpan.FromSeconds(2));
            var rejected = false;
            try
            {
                feed.GetManifestAsync().GetAwaiter().GetResult();
            }
            catch (UpdateException)
            {
                rejected = true;
            }
            Check(rejected, "redirección a host ajeno rechazada");
            Equal(1, badHost.RequestUris.Count, "no se contacta con el host ajeno");
        }

        var oversized = new FakeHttpHandler(_ =>
            BytesResponse(new byte[UpdateProtocol.MaxManifestBytes + 1], "application/json"));
        using (var client = new HttpClient(oversized))
        {
            var feed = new UpdateFeedClient(client, timeout: TimeSpan.FromSeconds(2));
            var rejected = false;
            try
            {
                feed.GetManifestAsync().GetAwaiter().GetResult();
            }
            catch (UpdateException)
            {
                rejected = true;
            }
            Check(rejected, "manifiesto mayor que el límite rechazado");
        }
    }

    private static void QuickControlMathBehavior()
    {
        Equal(60, QuickControlMath.Step(50, 10), "paso de brillo");
        Equal(0, QuickControlMath.Step(5, -10), "brillo limitado a 0");
        Equal(100, QuickControlMath.Step(95, 10), "brillo limitado a 100");
        Equal(45, QuickControlMath.Step(50, -5), "paso de volumen");
        Equal(0, QuickControlMath.ClampPercent(-20), "porcentaje negativo");
        Equal(100, QuickControlMath.ClampPercent(180), "porcentaje excesivo");
        Equal(50, QuickControlMath.PercentFromScalar(0.5f), "0,5 escalar a 50 %");
        Equal(100, QuickControlMath.PercentFromScalar(1f), "1,0 escalar a 100 %");
        Equal(0, QuickControlMath.PercentFromScalar(float.NaN), "NaN seguro");
        Equal(0.6f, QuickControlMath.ScalarFromPercent(60), "60 % a 0,6 escalar");
        Equal(1f, QuickControlMath.ScalarFromPercent(250), "escalar limitado a 1");
        Equal(QuickControlMath.BrightnessStep, 10, "paso de brillo público");
        Equal(QuickControlMath.VolumeStep, 5, "paso de volumen público");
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
        content.Headers.ContentType = new MediaTypeHeaderValue(mediaType);
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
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

internal sealed class FakeHttpHandler : HttpMessageHandler
{
    private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;

    public FakeHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) =>
        _responder = responder;

    public List<Uri> RequestUris { get; } = new();
    public List<string> UserAgents { get; } = new();
    public List<string> Accepts { get; } = new();

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (RequestUris)
        {
            RequestUris.Add(request.RequestUri!);
            UserAgents.Add(request.Headers.UserAgent.ToString());
            Accepts.Add(string.Join(", ", request.Headers.Accept.Select(v => v.ToString())));
        }
        return Task.FromResult(_responder(request));
    }
}

internal sealed class ProgressCollector<T> : IProgress<T>
{
    public List<T> Values { get; } = new();
    public void Report(T value) => Values.Add(value);
}

internal sealed class FakeFirmware : IFirmware
{
    public bool IsSimulation => true;
    public bool IsAvailable { get; set; } = true;
    public string StatusDetail { get; set; } = "Simulador de pruebas";
    public bool Disposed { get; private set; }
    public HashSet<string> FailMethods { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, double> SensorValues { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<RecordedCall> Calls { get; } = new();

    public FirmwareReadings ReadSensors()
    {
        var r = new FirmwareReadings();
        if (SensorValues.TryGetValue("CpuTemp", out var ct)) r.CpuTemp = ct;
        if (SensorValues.TryGetValue("GpuTemp", out var gt)) r.GpuTemp = gt;
        if (SensorValues.TryGetValue("Fan1", out var f1)) r.Fan1Rpm = f1;
        if (SensorValues.TryGetValue("Fan2", out var f2)) r.Fan2Rpm = f2;
        return r;
    }

    public FirmwareResult Invoke(string method, IReadOnlyDictionary<string, object>? args)
    {
        var copy = args is null
            ? new Dictionary<string, object>()
            : args.ToDictionary(kv => kv.Key, kv => kv.Value);
        var ok = IsAvailable && !FailMethods.Contains(method);
        Calls.Add(new RecordedCall(method, copy, ok));
        return ok ? FirmwareResult.Success() : FirmwareResult.Fail("fallo simulado");
    }

    public void RefreshConnection()
    {
    }

    public void Dispose() => Disposed = true;

    public sealed record RecordedCall(string Method, Dictionary<string, object> Args, bool Ok);
}

internal sealed class FakeSensors : ISensorFeed
{
    public SensorFrame Frame { get; set; }
    public bool Disposed { get; private set; }
    public string SourceDescription => "Simulador";

    public FakeSensors(SensorFrame frame) => Frame = frame;

    public SensorFrame Read(FirmwareReadings fw)
    {
        var copy = Frame.Clone();
        if (copy.CpuTemp is null && fw.CpuTemp is double ct) copy.CpuTemp = ct;
        if (copy.GpuTemp is null && fw.GpuTemp is double gt) copy.GpuTemp = gt;
        if (copy.Fan1Rpm is null && fw.Fan1Rpm is double f1) copy.Fan1Rpm = f1;
        if (copy.Fan2Rpm is null && fw.Fan2Rpm is double f2) copy.Fan2Rpm = f2;
        return copy;
    }

    public void Dispose() => Disposed = true;
}

internal sealed class FakeSystemStatus : ISystemStatusProvider
{
    public bool? OnAc { get; set; } = true;
    public string? Foreground { get; set; } = "explorer.exe";
    public string? GetForegroundExecutableName() => Foreground;
    public bool? IsOnAcPower() => OnAc;
}
