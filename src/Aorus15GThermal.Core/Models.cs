namespace Aorus15GThermal.Core;

public enum FanMode
{
    Normal,
    Quiet,
    Gaming,
    Turbo,
    Fixed,
    CappedAuto,
    Curve
}

public enum LogLevel
{
    Info,
    Success,
    Warning,
    Error
}

public enum HotkeyToggleOutcome
{
    Activated,
    Restored,
    NoChange,
    Failed
}

public enum PowerLineStatus
{
    Unknown,
    Ac,
    Battery
}

public sealed class GameProfileRule
{
    public string Executable { get; set; } = string.Empty;
    public FanMode Mode { get; set; } = FanMode.Gaming;

    public GameProfileRule Clone() => new() { Executable = Executable, Mode = Mode };
}

public sealed class HotkeyToggleResult
{
    public HotkeyToggleOutcome Outcome { get; init; }
    public string Message { get; init; } = string.Empty;
}

public sealed class CurvePoint
{
    public int Temperature { get; set; }
    public int Percent { get; set; }

    public CurvePoint()
    {
    }

    public CurvePoint(int temperature, int percent)
    {
        Temperature = temperature;
        Percent = percent;
    }

    public CurvePoint Clone() => new(Temperature, Percent);
}

public sealed class AppSettings
{
    public int Version { get; set; } = 1;
    public int FixedPercent { get; set; } = 60;
    public int CappedAutoPercent { get; set; } = 70;
    public List<CurvePoint> Curve { get; set; } = FanMath.DefaultCurve();
    public bool GuardEnabled { get; set; } = true;
    public int GuardThreshold { get; set; } = 93;
    public bool RestoreNormalOnExit { get; set; } = true;
    public bool AutoProfilesEnabled { get; set; } = true;
    public FanMode? AcProfile { get; set; } = FanMode.Normal;
    public FanMode? BatteryProfile { get; set; } = FanMode.Quiet;
    public List<GameProfileRule> GameRules { get; set; } = new();
    public int HotkeyMaxDurationMinutes { get; set; } = 0;
    public bool MinimizeToTrayOnClose { get; set; } = true;
    public int ThermalTestSeconds { get; set; } = 60;
    public int CurveCalibrationTargetC { get; set; } = 80;
    public int CurveCalibrationStageSeconds { get; set; } = 30;
    public bool ShowHud { get; set; }
    public bool ThermalLoggingEnabled { get; set; }
    public bool PowerModeLinkEnabled { get; set; }
    public bool AutoUpdateCheckEnabled { get; set; } = true;
    public DateTime? LastUpdateCheckUtc { get; set; }

    public AppSettings Clone() => new()
    {
        Version = Version,
        FixedPercent = FixedPercent,
        CappedAutoPercent = CappedAutoPercent,
        Curve = Curve.Select(p => p.Clone()).ToList(),
        GuardEnabled = GuardEnabled,
        GuardThreshold = GuardThreshold,
        RestoreNormalOnExit = RestoreNormalOnExit,
        AutoProfilesEnabled = AutoProfilesEnabled,
        AcProfile = AcProfile,
        BatteryProfile = BatteryProfile,
        GameRules = GameRules.Select(r => r.Clone()).ToList(),
        HotkeyMaxDurationMinutes = HotkeyMaxDurationMinutes,
        MinimizeToTrayOnClose = MinimizeToTrayOnClose,
        ThermalTestSeconds = ThermalTestSeconds,
        CurveCalibrationTargetC = CurveCalibrationTargetC,
        CurveCalibrationStageSeconds = CurveCalibrationStageSeconds,
        ShowHud = ShowHud,
        ThermalLoggingEnabled = ThermalLoggingEnabled,
        PowerModeLinkEnabled = PowerModeLinkEnabled,
        AutoUpdateCheckEnabled = AutoUpdateCheckEnabled,
        LastUpdateCheckUtc = LastUpdateCheckUtc
    };
}

public sealed class SensorFrame
{
    public double? CpuTemp { get; set; }
    public double? GpuTemp { get; set; }
    public double? Fan1Rpm { get; set; }
    public double? Fan2Rpm { get; set; }
    public string Fan1Name { get; set; } = "Ventilador CPU";
    public string Fan2Name { get; set; } = "Ventilador GPU";
    public string? GpuName { get; set; }
    public double CpuLoad { get; set; }
    public double? CpuFrequencyMhz { get; set; }
    public double? CpuCurrentMhz { get; set; }
    public double? CpuMaxMhz { get; set; }
    public double RamUsedGb { get; set; }
    public double RamTotalGb { get; set; }
    public string Source { get; set; } = "—";

    public double? MaxTemp
    {
        get
        {
            var values = new List<double>(2);
            if (CpuTemp is > 0 and < 130) values.Add(CpuTemp.Value);
            if (GpuTemp is > 0 and < 130) values.Add(GpuTemp.Value);
            return values.Count == 0 ? null : values.Max();
        }
    }

    public SensorFrame Clone() => (SensorFrame)MemberwiseClone();
}

public sealed class SensorSnapshot
{
    public DateTime Timestamp { get; init; }
    public SensorFrame Frame { get; init; } = new();
    public double? MaxTemp => Frame.MaxTemp;
}

public sealed class HistoryPoint
{
    public DateTime Timestamp { get; init; }
    public double? CpuTemp { get; init; }
    public double? GpuTemp { get; init; }
    public double? Fan1Rpm { get; init; }
    public double? Fan2Rpm { get; init; }
    public int? CommandedPercent { get; init; }
}

public sealed class LogEntry
{
    public DateTime Timestamp { get; init; } = DateTime.Now;
    public LogLevel Level { get; init; }
    public string Message { get; init; } = string.Empty;
}

public sealed class ThermalState
{
    public FanMode Mode { get; init; } = FanMode.Normal;
    public bool GuardActive { get; init; }
    public bool CurveFallback { get; init; }
    public bool HotkeyOverride { get; init; }
    public DateTime? TemporaryMaxUntil { get; init; }
    public bool ThermalTestActive { get; init; }
    public bool CurveCalibrationActive { get; init; }
    public PowerLineStatus PowerLine { get; init; }
    public string? ActiveGameRuleExecutable { get; init; }
    public bool AutoProfilesEnabled { get; init; }
    public int? CommandedPercent { get; init; }
    public bool FirmwareAvailable { get; init; }
    public string FirmwareStatus { get; init; } = string.Empty;
    public string LastMessage { get; init; } = string.Empty;
    public int GuardThreshold { get; init; }
    public bool GuardEnabled { get; init; }
    public DateTime UpdatedAt { get; init; }

    public int? EffectivePercent
    {
        get
        {
            if (GuardActive) return 100;
            if (HotkeyOverride) return 100;
            return CommandedPercent;
        }
    }
}

public sealed class FirmwareReadings
{
    public double? CpuTemp { get; set; }
    public double? GpuTemp { get; set; }
    public double? Fan1Rpm { get; set; }
    public double? Fan2Rpm { get; set; }
    public Dictionary<string, double> Raw { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<string> Errors { get; } = new();
    public string? PrimaryError { get; set; }
}

public sealed class FirmwareResult
{
    public bool Ok { get; init; }
    public Dictionary<string, object?> Values { get; init; } = new(StringComparer.OrdinalIgnoreCase);
    public string? Error { get; init; }

    public static FirmwareResult Success(Dictionary<string, object?>? values = null) =>
        new() { Ok = true, Values = values ?? new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase) };

    public static FirmwareResult Fail(string error) => new() { Ok = false, Error = error };
}

public sealed class FirmwareCall
{
    public string Method { get; init; } = string.Empty;
    public IReadOnlyDictionary<string, object> Args { get; init; } = new Dictionary<string, object>();
    public bool Optional { get; init; }
}

public sealed class PlanResult
{
    public bool Ok { get; init; }
    public List<string> EssentialErrors { get; init; } = new();
    public List<string> OptionalErrors { get; init; } = new();
}

public static class FanModes
{
    public static readonly IReadOnlyList<FanMode> Selectable = new[]
    {
        FanMode.Normal, FanMode.Quiet, FanMode.Gaming,
        FanMode.Turbo, FanMode.Fixed, FanMode.CappedAuto
    };

    public static string Label(FanMode mode) => mode switch
    {
        FanMode.Normal => "Normal",
        FanMode.Quiet => "Silencioso",
        FanMode.Gaming => "Gaming",
        FanMode.Turbo => "Turbo",
        FanMode.Fixed => "Manual",
        FanMode.CappedAuto => "Auto limitado",
        FanMode.Curve => "Mi curva",
        _ => mode.ToString()
    };

    public static string ShortLabel(FanMode mode) => mode switch
    {
        FanMode.Normal => "Automático de fábrica",
        FanMode.Quiet => "Bajo ruido",
        FanMode.Gaming => "Refrigeración reforzada",
        FanMode.Turbo => "100 % fijo",
        FanMode.Fixed => "Velocidad fija",
        FanMode.CappedAuto => "Automático con techo",
        FanMode.Curve => "Curva propia",
        _ => mode.ToString()
    };

    public static string Description(FanMode mode) => mode switch
    {
        FanMode.Normal => "Curva automática de fábrica. Equilibrio entre temperatura y ruido.",
        FanMode.Quiet => "Prioriza el mínimo ruido y limita el objetivo térmico de la GPU.",
        FanMode.Gaming => "Curva automática más agresiva para cargas sostenidas.",
        FanMode.Turbo => "Ambos ventiladores fijos al 100 %. Úsalo para cargas térmicas altas.",
        FanMode.Fixed => "Fija ambos ventiladores entre el 30 % y el 100 %.",
        FanMode.CappedAuto => "Curva automática del firmware con un techo de velocidad ajustable.",
        FanMode.Curve => "Curva temperatura → velocidad controlada por esta aplicación.",
        _ => string.Empty
    };
}
