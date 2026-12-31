using System.Globalization;
using System.Text;

namespace Aorus15GThermal.Core;

public enum ThermalTestPhase
{
    Idle,
    Loading,
    Cooling,
    Completed,
    Cancelled,
    Failed
}

public sealed class ThermalTestOptions
{
    public int LoadDurationSeconds { get; init; } = 60;
    public int MaxCooldownSeconds { get; init; } = 60;
    public double ThrottleTemperatureC { get; init; } = 90.0;
    public double FrequencyDropRatio { get; init; } = 0.10;
    public int WarmupSeconds { get; init; } = 5;
}

public sealed class ThermalTestSample
{
    public double ElapsedSeconds { get; init; }
    public string Phase { get; init; } = "Carga";
    public double? CpuTemp { get; init; }
    public double? GpuTemp { get; init; }
    public double? CpuFrequencyMhz { get; init; }
    public double? Fan1Rpm { get; init; }
    public double? Fan2Rpm { get; init; }
    public double? CpuLoad { get; init; }
    public bool GuardActive { get; init; }
    public bool Throttling { get; init; }
}

public sealed class ThermalTestResult
{
    public DateTime StartedAt { get; init; }
    public DateTime FinishedAt { get; init; }
    public ThermalTestPhase Phase { get; init; }
    public ThermalTestOptions Options { get; init; } = new();
    public string Profile { get; init; } = string.Empty;
    public double? StartCpuTemp { get; init; }
    public double? PeakCpuTemp { get; init; }
    public double? AverageLoadCpuTemp { get; init; }
    public double? EndCpuTemp { get; init; }
    public double? PeakFanRpm { get; init; }
    public double? MaxCpuFrequencyMhz { get; init; }
    public double? MinCpuFrequencyMhzUnderLoad { get; init; }
    public double ThrottleSeconds { get; init; }
    public double CooldownSeconds { get; init; }
    public bool FrequencyAvailable { get; init; }
    public bool ThrottlingDetected => ThrottleSeconds > 0.01;
    public string Verdict { get; init; } = string.Empty;
    public string Notes { get; init; } = string.Empty;
    public IReadOnlyList<ThermalTestSample> Samples { get; init; } = Array.Empty<ThermalTestSample>();
}

public sealed class ThermalTestStatus
{
    public ThermalTestPhase Phase { get; init; } = ThermalTestPhase.Idle;
    public ThermalTestOptions Options { get; init; } = new();
    public double ElapsedSeconds { get; init; }
    public double RemainingSeconds { get; init; }
    public double Progress { get; init; }
    public ThermalTestSample? LatestSample { get; init; }
    public ThermalTestResult? Result { get; init; }
    public bool IsActive => Phase is ThermalTestPhase.Loading or ThermalTestPhase.Cooling;
}

/// <summary>
/// Máquina de estados del test térmico. No genera la carga de CPU: eso lo hace
/// la capa Windows. Recibe las muestras del controlador y calcula límites,
/// enfriamiento y una detección orientativa de throttling.
/// </summary>
public sealed class ThermalTestRunner
{
    private readonly List<ThermalTestSample> _samples = new();
    private readonly Queue<double> _frequencyWindow = new();
    private ThermalTestOptions _options = new();
    private ThermalTestPhase _phase = ThermalTestPhase.Idle;
    private DateTime _startedAt;
    private DateTime _loadEndsAt;
    private DateTime _coolingStartedAt;
    private DateTime _lastSampleAt;
    private double? _initialCpuTemp;
    private double? _peakCpuTemp;
    private double _peakSmoothedFrequency;
    private double _throttleSeconds;
    private string _profile = string.Empty;
    private ThermalTestResult? _result;

    public ThermalTestPhase Phase => _phase;
    public bool IsActive => _phase is ThermalTestPhase.Loading or ThermalTestPhase.Cooling;
    public ThermalTestResult? Result => _result;
    public ThermalTestOptions Options => _options;

    public ThermalTestStatus Start(
        ThermalTestOptions options,
        SensorSnapshot? initialSnapshot,
        ThermalState initialThermalState,
        DateTime now)
    {
        _options = options;
        _samples.Clear();
        _frequencyWindow.Clear();
        _phase = ThermalTestPhase.Loading;
        _startedAt = now;
        _loadEndsAt = now.AddSeconds(Math.Max(5, options.LoadDurationSeconds));
        _coolingStartedAt = default;
        _lastSampleAt = now;
        _initialCpuTemp = initialSnapshot?.Frame.CpuTemp;
        _peakCpuTemp = _initialCpuTemp;
        _peakSmoothedFrequency = 0;
        _throttleSeconds = 0;
        _profile = $"{FanModes.Label(initialThermalState.Mode)}" +
                   (initialThermalState.EffectivePercent is int pct ? $" ({pct} %)" : string.Empty);
        _result = null;
        if (initialSnapshot is not null) AddSampleInternal(initialSnapshot, initialThermalState);
        return BuildStatus(now);
    }

    public ThermalTestStatus AddSample(SensorSnapshot snapshot, ThermalState state)
    {
        if (!IsActive) return BuildStatus(DateTime.Now);
        AddSampleInternal(snapshot, state);
        return BuildStatus(snapshot.Timestamp);
    }

    public ThermalTestStatus Cancel(DateTime now)
    {
        if (IsActive)
        {
            _phase = ThermalTestPhase.Cancelled;
            _result = BuildResult(now, cancelled: true);
        }
        return BuildStatus(now);
    }

    public ThermalTestStatus BuildStatus(DateTime now)
    {
        double elapsed;
        double remaining = 0;
        double progress;
        if (_phase is ThermalTestPhase.Loading or ThermalTestPhase.Cooling)
        {
            elapsed = Math.Max(0, (now - _startedAt).TotalSeconds);
            if (_phase == ThermalTestPhase.Loading)
            {
                remaining = Math.Max(0, (_loadEndsAt - now).TotalSeconds);
                progress = Math.Clamp(elapsed / Math.Max(1, _options.LoadDurationSeconds), 0, 1);
            }
            else
            {
                remaining = _coolingStartedAt == default
                    ? _options.MaxCooldownSeconds
                    : Math.Max(0, _options.MaxCooldownSeconds - (now - _coolingStartedAt).TotalSeconds);
                progress = 1;
            }
        }
        else if (_phase == ThermalTestPhase.Idle)
        {
            elapsed = 0;
            progress = 0;
        }
        else
        {
            elapsed = _result?.Samples.LastOrDefault()?.ElapsedSeconds ??
                      (_startedAt == default ? 0 : Math.Max(0, (now - _startedAt).TotalSeconds));
            progress = 1;
        }
        return new ThermalTestStatus
        {
            Phase = _phase,
            Options = _options,
            ElapsedSeconds = elapsed,
            RemainingSeconds = remaining,
            Progress = progress,
            LatestSample = _samples.LastOrDefault(),
            Result = _result
        };
    }

    private void AddSampleInternal(SensorSnapshot snapshot, ThermalState state)
    {
        var frame = snapshot.Frame;
        var elapsed = Math.Max(0, (snapshot.Timestamp - _startedAt).TotalSeconds);
        var samplePhase = _phase == ThermalTestPhase.Loading ? "Carga" : "Enfriamiento";

        if (_initialCpuTemp is null && frame.CpuTemp is double initial) _initialCpuTemp = initial;
        if (frame.CpuTemp is double cpu)
        {
            _peakCpuTemp = _peakCpuTemp is double peak ? Math.Max(peak, cpu) : cpu;
        }

        var throttling = false;
        if (_phase == ThermalTestPhase.Loading)
        {
            if (elapsed >= _options.WarmupSeconds && frame.CpuCurrentMhz is double frequency &&
                frequency > 100 && frame.CpuTemp is double currentTemp)
            {
                _frequencyWindow.Enqueue(frequency);
                while (_frequencyWindow.Count > 2) _frequencyWindow.Dequeue();
                if (_frequencyWindow.Count == 2)
                {
                    var smoothed = _frequencyWindow.Average();
                    if (smoothed > _peakSmoothedFrequency) _peakSmoothedFrequency = smoothed;
                    if (currentTemp >= _options.ThrottleTemperatureC &&
                        _peakSmoothedFrequency > 0 &&
                        smoothed < _peakSmoothedFrequency * (1.0 - _options.FrequencyDropRatio))
                    {
                        throttling = true;
                        var delta = Math.Clamp((snapshot.Timestamp - _lastSampleAt).TotalSeconds, 0.5, 5.0);
                        _throttleSeconds += delta;
                    }
                }
            }
            else
            {
                _frequencyWindow.Clear();
            }
        }

        _samples.Add(new ThermalTestSample
        {
            ElapsedSeconds = elapsed,
            Phase = samplePhase,
            CpuTemp = frame.CpuTemp,
            GpuTemp = frame.GpuTemp,
            CpuFrequencyMhz = frame.CpuCurrentMhz,
            Fan1Rpm = frame.Fan1Rpm,
            Fan2Rpm = frame.Fan2Rpm,
            CpuLoad = frame.CpuLoad,
            GuardActive = state.GuardActive,
            Throttling = throttling
        });
        _lastSampleAt = snapshot.Timestamp;

        if (_phase == ThermalTestPhase.Loading)
        {
            if (elapsed >= _options.LoadDurationSeconds)
            {
                _phase = ThermalTestPhase.Cooling;
                _coolingStartedAt = snapshot.Timestamp;
                _frequencyWindow.Clear();
            }
            return;
        }

        if (_phase == ThermalTestPhase.Cooling)
        {
            var cooled = frame.CpuTemp is double temp && _initialCpuTemp is double start &&
                         temp <= start + 5.0;
            var timeout = (snapshot.Timestamp - _coolingStartedAt).TotalSeconds >= _options.MaxCooldownSeconds;
            if (cooled || timeout)
            {
                _phase = ThermalTestPhase.Completed;
                _result = BuildResult(snapshot.Timestamp, cancelled: false);
            }
        }
    }

    private ThermalTestResult BuildResult(DateTime finishedAt, bool cancelled)
    {
        var loading = _samples.Where(s => s.Phase == "Carga").ToList();
        var loadTemps = loading.Where(s => s.CpuTemp is not null).Select(s => s.CpuTemp!.Value).ToList();
        var loadFreqs = loading.Where(s => s.CpuFrequencyMhz is double f && f > 100).Select(s => s.CpuFrequencyMhz!.Value).ToList();
        var fans = _samples.SelectMany(s => new[] { s.Fan1Rpm, s.Fan2Rpm })
            .Where(v => v is not null).Select(v => v!.Value).ToList();
        double? peak = _peakCpuTemp;
        double? avg = loadTemps.Count > 0 ? Math.Round(loadTemps.Average(), 1) : null;
        double? endTemp = _samples.LastOrDefault(s => s.CpuTemp is not null)?.CpuTemp;
        var frequencyAvailable = loadFreqs.Count > 0;
        string verdict;
        if (cancelled)
            verdict = "Cancelado";
        else if (peak is null)
            verdict = "Sin datos de temperatura";
        else if (_throttleSeconds > 0.01 || peak >= 95)
            verdict = "Revisar refrigeración";
        else if (peak >= 90)
            verdict = "Temperatura alta";
        else if (peak < 82)
            verdict = "Muy bueno";
        else
            verdict = "Correcto";

        var notes = new StringBuilder();
        if (cancelled) notes.Append("Test cancelado por el usuario. ");
        if (peak is null) notes.Append("No se recibió temperatura de CPU; el veredicto no es válido. ");
        if (!frequencyAvailable)
            notes.Append("No se pudo leer la frecuencia de CPU; la limitación térmica no se pudo determinar. ");
        else
            notes.Append($"Detección orientativa: se marca limitación con CPU ≥ {_options.ThrottleTemperatureC:0} °C y una caída sostenida ≥ {_options.FrequencyDropRatio * 100:0} % frente al máximo. ");
        if (_samples.Any(s => s.GuardActive))
            notes.Append("El guardián térmico se activó durante el test. ");
        var cooldown = 0.0;
        if (_coolingStartedAt != default)
            cooldown = Math.Max(0, (finishedAt - _coolingStartedAt).TotalSeconds);

        return new ThermalTestResult
        {
            StartedAt = _startedAt,
            FinishedAt = finishedAt,
            Phase = cancelled ? ThermalTestPhase.Cancelled : ThermalTestPhase.Completed,
            Options = _options,
            Profile = _profile,
            StartCpuTemp = _initialCpuTemp,
            PeakCpuTemp = peak,
            AverageLoadCpuTemp = avg,
            EndCpuTemp = endTemp,
            PeakFanRpm = fans.Count > 0 ? Math.Round(fans.Max()) : null,
            MaxCpuFrequencyMhz = frequencyAvailable ? Math.Round(loadFreqs.Max()) : null,
            MinCpuFrequencyMhzUnderLoad = frequencyAvailable ? Math.Round(loadFreqs.Min()) : null,
            ThrottleSeconds = Math.Round(_throttleSeconds, 1),
            CooldownSeconds = Math.Round(cooldown, 1),
            FrequencyAvailable = frequencyAvailable,
            Verdict = verdict,
            Notes = notes.ToString().Trim(),
            Samples = _samples.ToList()
        };
    }
}

public static class ThermalTestCsv
{
    public static string Build(ThermalTestResult result)
    {
        var culture = CultureInfo.CurrentCulture;
        var sb = new StringBuilder();
        sb.AppendLine("# AORUS 15G Thermal Control - Test de salud termica");
        sb.AppendLine($"# Fecha;{result.FinishedAt:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine($"# Perfil;{Csv(result.Profile)}");
        sb.AppendLine($"# Duracion_carga_s;{result.Options.LoadDurationSeconds}");
        sb.AppendLine($"# Temp_inicial_C;{Num(result.StartCpuTemp, "0.0", culture)}");
        sb.AppendLine($"# Temp_maxima_C;{Num(result.PeakCpuTemp, "0.0", culture)}");
        sb.AppendLine($"# Temp_media_carga_C;{Num(result.AverageLoadCpuTemp, "0.0", culture)}");
        sb.AppendLine($"# Temp_final_C;{Num(result.EndCpuTemp, "0.0", culture)}");
        sb.AppendLine($"# RPM_max;{Num(result.PeakFanRpm, "0", culture)}");
        sb.AppendLine($"# Frecuencia_max_MHz;{Num(result.MaxCpuFrequencyMhz, "0", culture)}");
        sb.AppendLine($"# Frecuencia_min_carga_MHz;{Num(result.MinCpuFrequencyMhzUnderLoad, "0", culture)}");
        sb.AppendLine($"# Segundos_limitacion_termica;{result.ThrottleSeconds.ToString("0.0", culture)}");
        sb.AppendLine($"# Enfriamiento_s;{result.CooldownSeconds.ToString("0.0", culture)}");
        sb.AppendLine($"# Veredicto;{Csv(result.Verdict)}");
        sb.AppendLine($"# Notas;{Csv(result.Notes)}");
        sb.AppendLine("tiempo_s;fase;cpu_c;gpu_c;frecuencia_mhz;rpm_cpu;rpm_gpu;carga_cpu_pct;guardian;limitacion_termica");
        foreach (var sample in result.Samples)
        {
            sb.Append(sample.ElapsedSeconds.ToString("0.0", culture)).Append(';')
                .Append(Csv(sample.Phase)).Append(';')
                .Append(Num(sample.CpuTemp, "0.0", culture)).Append(';')
                .Append(Num(sample.GpuTemp, "0.0", culture)).Append(';')
                .Append(Num(sample.CpuFrequencyMhz, "0", culture)).Append(';')
                .Append(Num(sample.Fan1Rpm, "0", culture)).Append(';')
                .Append(Num(sample.Fan2Rpm, "0", culture)).Append(';')
                .Append(Num(sample.CpuLoad, "0.0", culture)).Append(';')
                .Append(sample.GuardActive ? "Si" : "No").Append(';')
                .Append(sample.Throttling ? "Si" : "No").AppendLine();
        }
        return sb.ToString();
    }

    private static string Num(double? value, string format, CultureInfo culture) =>
        value is double v ? v.ToString(format, culture) : string.Empty;

    private static string Csv(string? text)
    {
        text ??= string.Empty;
        return text.Contains(';') || text.Contains('"') || text.Contains('\n')
            ? "\"" + text.Replace("\"", "\"\"") + "\""
            : text;
    }
}
