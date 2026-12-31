using System.Globalization;

namespace Aorus15GThermal.Core;

/// <summary>
/// Formato del registro térmico continuo: una fila por lectura del controlador,
/// con separador «;» para abrirla directamente en Excel en español. El registro
/// escribe la cabecera al crear el archivo y añade una fila por muestra.
/// </summary>
public static class ThermalLogCsv
{
    public const string Header =
        "fecha_hora;cpu_c;gpu_c;max_c;rpm_cpu;rpm_gpu;perfil;salida_pct;guardian;" +
        "max_temporal;calibracion;test_termico;alimentacion;carga_cpu_pct;" +
        "freq_actual_mhz;freq_max_mhz;fuente";

    public static string BuildRow(DateTime timestamp, SensorFrame frame, ThermalState state)
    {
        var culture = CultureInfo.CurrentCulture;
        var parts = new[]
        {
            timestamp.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
            Num(frame.CpuTemp, "0.0", culture),
            Num(frame.GpuTemp, "0.0", culture),
            Num(frame.MaxTemp, "0.0", culture),
            Num(frame.Fan1Rpm, "0", culture),
            Num(frame.Fan2Rpm, "0", culture),
            Escape(FanModes.Label(state.Mode)),
            state.EffectivePercent?.ToString(culture) ?? string.Empty,
            state.GuardActive ? "Si" : "No",
            state.HotkeyOverride ? "Si" : "No",
            state.CurveCalibrationActive ? "Si" : "No",
            state.ThermalTestActive ? "Si" : "No",
            PowerLabel(state.PowerLine),
            frame.CpuLoad.ToString("0.0", culture),
            Num(frame.CpuCurrentMhz, "0", culture),
            Num(frame.CpuMaxMhz, "0", culture),
            Escape(frame.Source)
        };
        return string.Join(";", parts);
    }

    private static string PowerLabel(PowerLineStatus power) => power switch
    {
        PowerLineStatus.Ac => "Corriente",
        PowerLineStatus.Battery => "Batería",
        _ => "Desconocido"
    };

    private static string Num(double? value, string format, CultureInfo culture) =>
        value is double v ? v.ToString(format, culture) : string.Empty;

    private static string Escape(string? text)
    {
        text ??= string.Empty;
        return text.Contains(';') || text.Contains('"') || text.Contains('\n') || text.Contains('\r')
            ? "\"" + text.Replace("\"", "\"\"") + "\""
            : text;
    }
}
