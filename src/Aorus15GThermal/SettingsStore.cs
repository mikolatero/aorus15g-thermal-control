using System.Text.Json;
using Aorus15GThermal.Core;

namespace Aorus15GThermal;

public sealed class SettingsStore
{
    private readonly object _sync = new();
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public string RootDirectory { get; }
    public string SettingsPath { get; }
    public string LogDirectory { get; }
    public string LogPath { get; }
    public string? LastError { get; private set; }

    public SettingsStore(bool demo = false)
    {
        RootDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            demo ? "Aorus15GThermal-Demo" : "Aorus15GThermal");
        SettingsPath = Path.Combine(RootDirectory, "settings.json");
        LogDirectory = Path.Combine(RootDirectory, "logs");
        LogPath = Path.Combine(LogDirectory, "aorus15g-thermal.log");
    }

    public AppSettings Load()
    {
        lock (_sync)
        {
            try
            {
                if (!File.Exists(SettingsPath)) return Normalize(new AppSettings());
                var json = File.ReadAllText(SettingsPath);
                var settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                return Normalize(settings ?? new AppSettings());
            }
            catch (Exception ex)
            {
                LastError = ex.Message;
                return Normalize(new AppSettings());
            }
        }
    }

    public bool Save(AppSettings settings, out string? error)
    {
        lock (_sync)
        {
            error = null;
            try
            {
                var normalized = Normalize(settings);
                Directory.CreateDirectory(RootDirectory);
                var temporary = SettingsPath + ".tmp";
                File.WriteAllText(temporary, JsonSerializer.Serialize(normalized, JsonOptions));
                File.Move(temporary, SettingsPath, overwrite: true);
                return true;
            }
            catch (Exception ex)
            {
                LastError = ex.Message;
                error = ex.Message;
                return false;
            }
        }
    }

    private static AppSettings Normalize(AppSettings settings)
    {
        settings.Version = 5;
        settings.FixedPercent = FanMath.ClampPercent(settings.FixedPercent);
        settings.CappedAutoPercent = FanMath.ClampPercent(settings.CappedAutoPercent);
        settings.Curve = FanMath.SanitizeCurve(settings.Curve);
        settings.GuardThreshold = Math.Clamp(settings.GuardThreshold, 75, 100);
        if (settings.AcProfile is FanMode ac && !Enum.IsDefined(ac)) settings.AcProfile = null;
        if (settings.BatteryProfile is FanMode battery && !Enum.IsDefined(battery)) settings.BatteryProfile = null;
        var cleanRules = new List<GameProfileRule>();
        foreach (var rule in settings.GameRules ?? new List<GameProfileRule>())
        {
            if (rule is null || string.IsNullOrWhiteSpace(rule.Executable) || !Enum.IsDefined(rule.Mode)) continue;
            var name = Path.GetFileName(rule.Executable.Trim());
            if (string.IsNullOrWhiteSpace(name)) continue;
            if (cleanRules.Any(r => r.Executable.Equals(name, StringComparison.OrdinalIgnoreCase))) continue;
            cleanRules.Add(new GameProfileRule { Executable = name, Mode = rule.Mode });
            if (cleanRules.Count >= 50) break;
        }
        settings.GameRules = cleanRules;
        if (settings.HotkeyMaxDurationMinutes is not (0 or 5 or 10 or 15 or 30)) settings.HotkeyMaxDurationMinutes = 0;
        if (settings.ThermalTestSeconds is not (30 or 60 or 180)) settings.ThermalTestSeconds = 60;
        if (settings.CurveCalibrationTargetC is not (70 or 75 or 80 or 85)) settings.CurveCalibrationTargetC = 80;
        if (settings.CurveCalibrationStageSeconds is not (20 or 30 or 45 or 60)) settings.CurveCalibrationStageSeconds = 30;
        if (settings.LastUpdateCheckUtc is DateTime lastCheck)
            settings.LastUpdateCheckUtc = lastCheck.ToUniversalTime();
        return settings;
    }
}
