using System.Management;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using Aorus15GThermal.Core;

namespace Aorus15GThermal;

public static class DiagnosticsReportBuilder
{
    public static string Build(MainForm host)
    {
        var sb = new StringBuilder();
        var controller = host.Controller;
        var settings = controller.SnapshotSettings();
        var state = controller.State;
        var snapshot = controller.Snapshot;

        sb.AppendLine("AORUS 15G · THERMAL CONTROL — INFORME DE DIAGNÓSTICO");
        sb.AppendLine("========================================================");
        sb.AppendLine($"Generado: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine($"Aplicación: {typeof(DiagnosticsReportBuilder).Assembly.GetName().Version} · {(host.IsDemo ? "SIMULACIÓN (--demo)" : "HARDWARE REAL")}");
        sb.AppendLine();

        sb.AppendLine("=== ESTADO ACTUAL ===");
        sb.AppendLine($"Perfil seleccionado: {FanModes.Label(state.Mode)}");
        sb.AppendLine($"Guardián térmico: {(state.GuardActive ? "ACTIVO (100 % forzado)" : state.GuardEnabled ? $"armado a {state.GuardThreshold} °C" : "desactivado")}");
        sb.AppendLine($"Automatización: {(state.AutoProfilesEnabled ? "activada" : "desactivada")} · Alimentación: {state.PowerLine} · Juego activo: {state.ActiveGameRuleExecutable ?? "ninguno"}");
        sb.AppendLine($"Máximo temporal: {(state.HotkeyOverride ? (state.TemporaryMaxUntil is DateTime until ? $"activo hasta {until:HH:mm:ss}" : "activo sin límite") : "inactivo")} · Test térmico: {(state.ThermalTestActive ? "en curso" : "inactivo")} · Calibración de curva: {(state.CurveCalibrationActive ? "en curso" : "inactiva")}");
        sb.AppendLine($"Salida efectiva: {(state.EffectivePercent is int pct ? pct + " %" : "automática del firmware")}");
        sb.AppendLine($"Respaldo de curva: {(state.CurveFallback ? "sí, sin sensores fiables" : "no")}");
        sb.AppendLine($"Firmware: {(state.FirmwareAvailable ? "disponible" : "NO disponible")} · {state.FirmwareStatus}");
        sb.AppendLine($"Atajo Fn+F1: {host.HotkeyStatus}");
        sb.AppendLine($"Brillo: {(host.IsDemo ? "no se consulta en modo demo" : host.IsBrightnessAvailable ? $"{host.BrightnessPercent} % ({host.BrightnessSourceDescription})" : "no disponible")}");
        sb.AppendLine($"Volumen: {(host.IsDemo ? "no se consulta en modo demo" : host.IsVolumeAvailable ? $"{host.VolumePercent} % · {(host.IsVolumeMuted ? "silenciado" : "con sonido")}" : "no disponible")}");
        sb.AppendLine($"Último mensaje: {state.LastMessage}");
        if (snapshot is not null)
        {
            var f = snapshot.Frame;
            sb.AppendLine($"Lectura ({snapshot.Timestamp:HH:mm:ss}): CPU {Format(f.CpuTemp, "0.0", "—")} °C · GPU {Format(f.GpuTemp, "0.0", "—")} °C · " +
                          $"Ventilador CPU {Format(f.Fan1Rpm, "0", "—")} RPM · Ventilador GPU {Format(f.Fan2Rpm, "0", "—")} RPM");
            sb.AppendLine($"Fuente de sensores: {f.Source}");
            sb.AppendLine($"Carga CPU: {f.CpuLoad:0.0} % · Frecuencia base: {Format(f.CpuFrequencyMhz, "0", "—")} MHz · RAM: {f.RamUsedGb:0.0}/{f.RamTotalGb:0.0} GB");
            sb.AppendLine($"Frecuencia actual: {Format(f.CpuCurrentMhz, "0", "—")} MHz · máxima notificada: {Format(f.CpuMaxMhz, "0", "—")} MHz");
            sb.AppendLine($"CPU: {(string.IsNullOrWhiteSpace(host.WindowsFeed?.CpuName) ? "no detectada" : host.WindowsFeed!.CpuName)}" +
                          $"{(string.IsNullOrWhiteSpace(f.GpuName) ? "" : " · GPU: " + f.GpuName)}");
        }
        else
        {
            sb.AppendLine("Lectura: aún no hay ninguna muestra.");
        }
        if (host.WindowsFeed is not null)
        {
            sb.AppendLine($"Temperatura GPU NVIDIA (NVAPI): {host.WindowsFeed.NvidiaStatus}");
            sb.AppendLine($"Respaldo LibreHardwareMonitor: {host.WindowsFeed.LhmStatus}");
            sb.AppendLine($"Respaldo ACPI térmico: {host.WindowsFeed.AcpiStatus}");
        }
        sb.AppendLine();

        sb.AppendLine("=== EQUIPO Y SISTEMA ===");
        sb.AppendLine($"Fabricante: {QueryWmi("SELECT Manufacturer FROM Win32_ComputerSystem", "Manufacturer")}");
        sb.AppendLine($"Modelo: {QueryWmi("SELECT Model FROM Win32_ComputerSystem", "Model")}");
        sb.AppendLine($"BIOS: {QueryWmi("SELECT SMBIOSBIOSVersion FROM Win32_BIOS", "SMBIOSBIOSVersion")} · fecha {QueryWmi("SELECT ReleaseDate FROM Win32_BIOS", "ReleaseDate")}");
        var gpus = QueryAll("SELECT Name FROM Win32_VideoController", "Name");
        sb.AppendLine($"GPU(s): {(gpus.Count > 0 ? string.Join(" | ", gpus) : "no detectada")}");
        sb.AppendLine($"SO: {RuntimeInformation.OSDescription} ({RuntimeInformation.OSArchitecture})");
        sb.AppendLine($".NET: {RuntimeInformation.FrameworkDescription}");
        sb.AppendLine($"Proceso: {(Environment.Is64BitProcess ? "x64" : "x86")} · Administrador: {IsAdministrator()}");
        sb.AppendLine();

        sb.AppendLine("=== WMI GIGABYTE (root\\WMI) ===");
        if (controller.Firmware is WmiFirmware wmi)
        {
            var diag = wmi.CollectDiagnostics();
            sb.AppendLine($"Conectado: {diag.Connected} · {diag.Status}");
            sb.AppendLine($"GB_WMIACPI_Set: {(diag.SetAvailable ? $"presente ({diag.SetInstanceCount} instancia(s))" : "AUSENTE")}");
            sb.AppendLine($"GB_WMIACPI_Get: {(diag.GetAvailable ? $"presente ({diag.GetInstanceCount} instancia(s))" : "AUSENTE")}");
            if (diag.Instances.Count > 0)
                sb.AppendLine("Instancias: " + string.Join(" | ", diag.Instances.Distinct()));
            sb.AppendLine($"Métodos Set ({diag.SetMethods.Count}):");
            foreach (var method in diag.SetMethods) sb.AppendLine("  " + method);
            sb.AppendLine($"Métodos Get ({diag.GetMethods.Count}):");
            foreach (var method in diag.GetMethods) sb.AppendLine("  " + method);
            if (diag.Warnings.Count > 0)
            {
                sb.AppendLine("Avisos:");
                foreach (var warning in diag.Warnings) sb.AppendLine("  " + warning);
            }
            if (diag.GetterResults.Count > 0)
            {
                sb.AppendLine("Lecturas directas de getters:");
                foreach (var pair in diag.GetterResults) sb.AppendLine($"  {pair.Key}: {pair.Value}");
            }
        }
        else
        {
            sb.AppendLine("Modo simulación: no se consulta el hardware real.");
        }
        sb.AppendLine();

        sb.AppendLine("=== CONFIGURACIÓN ===");
        sb.AppendLine($"Manual: {settings.FixedPercent} % · Auto limitado: {settings.CappedAutoPercent} %");
        sb.AppendLine($"Guardián: {(settings.GuardEnabled ? "activado" : "desactivado")} · umbral {settings.GuardThreshold} °C · liberación {Math.Max(45, settings.GuardThreshold - 8)} °C");
        sb.AppendLine($"Perfiles automáticos: {(settings.AutoProfilesEnabled ? "activados" : "desactivados")} · Corriente: {ProfileName(settings.AcProfile)} · Batería: {ProfileName(settings.BatteryProfile)}");
        sb.AppendLine("Reglas de juego: " + (settings.GameRules.Count == 0 ? "ninguna" : string.Join(" · ", settings.GameRules.Select(r => $"{r.Executable}→{FanModes.Label(r.Mode)}"))));
        sb.AppendLine($"Fn+F1: duración por defecto {DurationName(settings.HotkeyMaxDurationMinutes)} · mantener en bandeja al cerrar: {(settings.MinimizeToTrayOnClose ? "sí" : "no")}");
        sb.AppendLine($"Test térmico: duración preferida {settings.ThermalTestSeconds} s · detección orientativa a ≥90 °C con caída sostenida ≥10 % de frecuencia");
        sb.AppendLine($"Calibración de curva: objetivo {settings.CurveCalibrationTargetC} °C · {settings.CurveCalibrationStageSeconds} s por fase · fases 25/50/75/100 % de CPU · temperatura de control = la mayor entre CPU y GPU");
        var calibration = controller.CurrentCurveCalibrationResult;
        if (calibration is not null)
            sb.AppendLine($"Última calibración: {calibration.Verdict} · CPU máx {Format(calibration.PeakCpuTempC, "0.0", "—")} °C · GPU máx {Format(calibration.PeakGpuTempC, "0.0", "—")} °C · curva {calibration.FinalCurve.Count} puntos");
        sb.AppendLine($"Restaurar Normal al cerrar: {(settings.RestoreNormalOnExit ? "sí" : "NO")}");
        sb.AppendLine($"Sistema: HUD compacto {(settings.ShowHud ? "activado" : "desactivado")} · Registro térmico continuo {(settings.ThermalLoggingEnabled ? "activado" : "desactivado")} · Modo de energía de Windows enlazado {(settings.PowerModeLinkEnabled ? "sí" : "no")}");
        sb.AppendLine("Curva (°C → %): " + string.Join(" · ", settings.Curve.Select(p => $"{p.Temperature}→{p.Percent}")));
        sb.AppendLine($"Ajustes: {host.SettingsStore.SettingsPath}");
        sb.AppendLine($"Registro: {host.FileLog.Path}");
        sb.AppendLine($"Muestras en historial: {controller.History.Count}");
        sb.AppendLine();

        sb.AppendLine("=== REGISTRO RECIENTE ===");
        var logs = controller.Logs.TakeLast(100).ToList();
        if (logs.Count == 0) sb.AppendLine("(vacío)");
        foreach (var entry in logs)
            sb.AppendLine($"{entry.Timestamp:HH:mm:ss.fff} [{entry.Level}] {entry.Message}");

        sb.AppendLine();
        sb.AppendLine("Consejo: si falta GB_WMIACPI_Set/Get, el firmware no expone la interfaz ACPI que usa");
        sb.AppendLine("esta aplicación. No se debe forzar el acceso directo al EC como sustituto.");
        return sb.ToString();
    }

    private static string Format(double? value, string format, string fallback) =>
        value is double v ? v.ToString(format) : fallback;

    private static string ProfileName(FanMode? mode) => mode is FanMode m ? FanModes.Label(m) : "No cambiar";
    private static string DurationName(int minutes) => minutes > 0 ? $"{minutes} min" : "hasta segunda pulsación";

    private static bool IsAdministrator()
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }

    private static string QueryWmi(string query, string property)
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(@"root\cimv2", query);
            using var results = searcher.Get();
            foreach (ManagementObject item in results)
            {
                try
                {
                    var value = item[property]?.ToString();
                    if (!string.IsNullOrWhiteSpace(value)) return value!;
                }
                finally
                {
                    item.Dispose();
                }
            }
        }
        catch
        {
        }
        return "no disponible";
    }

    private static List<string> QueryAll(string query, string property)
    {
        var values = new List<string>();
        try
        {
            using var searcher = new ManagementObjectSearcher(@"root\cimv2", query);
            using var results = searcher.Get();
            foreach (ManagementObject item in results)
            {
                try
                {
                    var value = item[property]?.ToString();
                    if (!string.IsNullOrWhiteSpace(value)) values.Add(value!);
                }
                finally
                {
                    item.Dispose();
                }
            }
        }
        catch
        {
        }
        return values;
    }
}
