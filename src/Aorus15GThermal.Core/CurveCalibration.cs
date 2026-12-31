namespace Aorus15GThermal.Core;

public enum CurveCalibrationPhase
{
    Idle,
    Loading,
    Completed,
    Cancelled,
    Failed
}

/// <summary>
/// Parámetros del benchmark de calibración de la curva. La temperatura de
/// control es siempre la mayor entre CPU y GPU: el mismo valor que usa la
/// curva al aplicarse. Para que el calor de la GPU cuente de verdad hay que
/// ejecutar una carga real de GPU (por ejemplo, el juego) durante el proceso.
/// </summary>
public sealed class CurveCalibrationOptions
{
    public double TargetTemperatureC { get; set; } = 80.0;
    public int[] LoadSteps { get; set; } = { 25, 50, 75, 100 };
    public int SecondsPerStage { get; set; } = 30;
    public double ToleranceC { get; set; } = 2.0;
    public double HardAbortTemperatureC { get; set; } = 92.0;
    public int ExtensionSeconds { get; set; } = 6;
    public int MaxExtensionSeconds { get; set; } = 30;
    public double FanChangeIntervalSeconds { get; set; } = 4.0;
    public int MinStageSecondsForDecrease { get; set; } = 8;

    public CurveCalibrationOptions Clone() => new()
    {
        TargetTemperatureC = TargetTemperatureC,
        LoadSteps = LoadSteps.ToArray(),
        SecondsPerStage = SecondsPerStage,
        ToleranceC = ToleranceC,
        HardAbortTemperatureC = HardAbortTemperatureC,
        ExtensionSeconds = ExtensionSeconds,
        MaxExtensionSeconds = MaxExtensionSeconds,
        FanChangeIntervalSeconds = FanChangeIntervalSeconds,
        MinStageSecondsForDecrease = MinStageSecondsForDecrease
    };
}

public sealed class CurveCalibrationStageResult
{
    public int LoadPercent { get; init; }
    public int FanPercent { get; init; }
    public double? CpuTempC { get; init; }
    public double? GpuTempC { get; init; }
    public double? TemperatureC { get; init; }
    public double DurationSeconds { get; init; }
    public bool Met { get; init; }
}

public sealed class CurveCalibrationResult
{
    public DateTime StartedAt { get; init; }
    public DateTime FinishedAt { get; init; }
    public CurveCalibrationPhase Phase { get; init; }
    public CurveCalibrationOptions Options { get; init; } = new();
    public IReadOnlyList<CurveCalibrationStageResult> Stages { get; init; } = Array.Empty<CurveCalibrationStageResult>();
    public IReadOnlyList<CurvePoint> FinalCurve { get; init; } = Array.Empty<CurvePoint>();
    public IReadOnlyList<CurvePoint> PreviousCurve { get; init; } = Array.Empty<CurvePoint>();
    public double? InitialCpuTempC { get; init; }
    public double? InitialGpuTempC { get; init; }
    public double? PeakCpuTempC { get; init; }
    public double? PeakGpuTempC { get; init; }
    public double? PeakTemperatureC { get; init; }
    public int GpuDominantSamples { get; init; }
    public int TemperatureSamples { get; init; }
    public string Verdict { get; init; } = string.Empty;
    public string Notes { get; init; } = string.Empty;
    public bool TargetReached { get; init; }
}

public sealed class CurveCalibrationStatus
{
    public CurveCalibrationPhase Phase { get; init; } = CurveCalibrationPhase.Idle;
    public CurveCalibrationOptions Options { get; init; } = new();
    public int StageIndex { get; init; }
    public int StageCount { get; init; }
    public int CurrentLoadPercent { get; init; }
    public int FanPercent { get; init; }
    public double ElapsedSeconds { get; init; }
    public double StageRemainingSeconds { get; init; }
    public double TotalRemainingSeconds { get; init; }
    public double Progress { get; init; }
    public double? LatestCpuTempC { get; init; }
    public double? LatestGpuTempC { get; init; }
    public double? LatestTemperatureC { get; init; }
    public double? PeakTemperatureC { get; init; }
    public IReadOnlyList<CurveCalibrationStageResult> CompletedStages { get; init; } =
        Array.Empty<CurveCalibrationStageResult>();
    public IReadOnlyList<CurvePoint> ProvisionalCurve { get; init; } = Array.Empty<CurvePoint>();
    public CurveCalibrationResult? Result { get; init; }
    public string StageLabel { get; init; } = string.Empty;
    public bool IsActive => Phase == CurveCalibrationPhase.Loading;
}

/// <summary>
/// Máquina de estados pura del benchmark de calibración. No escribe en el
/// firmware ni genera carga: recibe las temperaturas y propone el porcentaje
/// de ventilador que el controlador debe aplicar. En cada fase de carga busca
/// la velocidad mínima que mantiene la temperatura de control (la mayor entre
/// CPU y GPU) en el objetivo; al terminar, construye la curva con los puntos
/// medidos (temperatura → velocidad).
/// </summary>
public sealed class CurveCalibrationRunner
{
    public const int TemperatureLostSamples = 2;

    private readonly List<CurveCalibrationStageResult> _stages = new();
    private CurveCalibrationOptions _options = new();
    private List<CurvePoint> _previousCurve = new();
    private CurveCalibrationPhase _phase = CurveCalibrationPhase.Idle;
    private DateTime _startedAt;
    private DateTime _stageStartedAt;
    private DateTime _stageEndsAt;
    private DateTime _lastFanChangeAt;
    private DateTime _finishedAt;
    private int _stageIndex;
    private int _fanPercent = 30;
    private int _missingTemperatureSamples;
    private double? _lastCpuTempC;
    private double? _lastGpuTempC;
    private double? _initialCpuTempC;
    private double? _initialGpuTempC;
    private double? _peakCpuTempC;
    private double? _peakGpuTempC;
    private double? _peakTemperatureC;
    private int _gpuDominantSamples;
    private int _temperatureSamples;
    private string _failureReason = string.Empty;
    private CurveCalibrationResult? _result;

    public CurveCalibrationPhase Phase => _phase;
    public bool IsActive => _phase == CurveCalibrationPhase.Loading;
    public CurveCalibrationResult? Result => _result;
    public CurveCalibrationOptions Options => _options;

    public static CurveCalibrationOptions Normalize(CurveCalibrationOptions? options)
    {
        var source = options ?? new CurveCalibrationOptions();
        var steps = (source.LoadSteps ?? Array.Empty<int>())
            .Where(p => p is >= 5 and <= 100)
            .Distinct()
            .OrderBy(p => p)
            .Take(6)
            .ToArray();
        if (steps.Length == 0) steps = new[] { 25, 50, 75, 100 };
        var target = Math.Clamp(source.TargetTemperatureC, 60.0, 90.0);
        var tolerance = Math.Clamp(source.ToleranceC, 1.0, 4.0);
        var abort = Math.Clamp(source.HardAbortTemperatureC, 65.0, 97.0);
        if (abort <= target + tolerance) abort = Math.Min(97.0, target + tolerance + 1.0);
        var extension = Math.Clamp(source.ExtensionSeconds, 0, 30);
        var maxExtension = Math.Max(extension, Math.Clamp(source.MaxExtensionSeconds, 0, 120));
        return new CurveCalibrationOptions
        {
            TargetTemperatureC = target,
            LoadSteps = steps,
            SecondsPerStage = Math.Clamp(source.SecondsPerStage, 5, 120),
            ToleranceC = tolerance,
            HardAbortTemperatureC = abort,
            ExtensionSeconds = extension,
            MaxExtensionSeconds = maxExtension,
            FanChangeIntervalSeconds = Math.Clamp(source.FanChangeIntervalSeconds, 0.5, 30.0),
            MinStageSecondsForDecrease = Math.Clamp(source.MinStageSecondsForDecrease, 0, 60)
        };
    }

    public CurveCalibrationStatus Start(
        CurveCalibrationOptions options,
        double? initialCpuTempC,
        double? initialGpuTempC,
        int initialFanPercent,
        DateTime now,
        IEnumerable<CurvePoint>? previousCurve = null)
    {
        _options = Normalize(options);
        _previousCurve = previousCurve is null
            ? new List<CurvePoint>()
            : FanMath.SanitizeCurve(previousCurve);
        _stages.Clear();
        _phase = CurveCalibrationPhase.Loading;
        _startedAt = now;
        _finishedAt = default;
        _stageIndex = 0;
        _stageStartedAt = now;
        _stageEndsAt = now.AddSeconds(_options.SecondsPerStage);
        _lastFanChangeAt = now;
        _fanPercent = FanMath.ClampPercent(initialFanPercent);
        _missingTemperatureSamples = 0;
        _lastCpuTempC = initialCpuTempC;
        _lastGpuTempC = initialGpuTempC;
        _initialCpuTempC = initialCpuTempC;
        _initialGpuTempC = initialGpuTempC;
        _peakCpuTempC = initialCpuTempC;
        _peakGpuTempC = initialGpuTempC;
        _peakTemperatureC = MaxValid(initialCpuTempC, initialGpuTempC);
        _gpuDominantSamples = 0;
        _temperatureSamples = 0;
        _failureReason = string.Empty;
        _result = null;
        Observe(initialCpuTempC, initialGpuTempC);
        return BuildStatus(now);
    }

    public CurveCalibrationStatus AddSample(DateTime now, double? cpuTempC, double? gpuTempC)
    {
        if (!IsActive) return BuildStatus(now);

        _lastCpuTempC = cpuTempC;
        _lastGpuTempC = gpuTempC;
        Observe(cpuTempC, gpuTempC);
        var temperature = MaxValid(cpuTempC, gpuTempC);
        if (temperature is null)
        {
            _missingTemperatureSamples++;
            if (_missingTemperatureSamples >= TemperatureLostSamples)
            {
                RecordCurrentStage(now, false, null);
                FailInternal(now, "No se recibió temperatura fiable de CPU/GPU; el benchmark se detuvo.");
            }
            return BuildStatus(now);
        }
        _missingTemperatureSamples = 0;

        if (temperature.Value >= _options.HardAbortTemperatureC)
        {
            RecordCurrentStage(now, false, temperature);
            FailInternal(now,
                $"La temperatura alcanzó {temperature.Value:0.0} °C (límite de seguridad " +
                $"{_options.HardAbortTemperatureC:0} °C); el benchmark se detuvo.");
            return BuildStatus(now);
        }

        UpdateFan(now, temperature.Value);

        if (now >= _stageEndsAt)
        {
            if (temperature.Value > _options.TargetTemperatureC + _options.ToleranceC)
            {
                var elapsedStage = Math.Max(0, (now - _stageStartedAt).TotalSeconds);
                var extensionUsed = elapsedStage - _options.SecondsPerStage;
                if (extensionUsed >= _options.MaxExtensionSeconds || _options.ExtensionSeconds <= 0)
                {
                    RecordCurrentStage(now, false, temperature);
                    FailInternal(now,
                        $"No se alcanzó el objetivo en la fase de {_options.LoadSteps[_stageIndex]} % de CPU " +
                        $"({temperature.Value:0.0} °C con el ventilador al {_fanPercent} %).");
                    return BuildStatus(now);
                }
                _stageEndsAt = now.AddSeconds(_options.ExtensionSeconds);
                return BuildStatus(now);
            }

            RecordCurrentStage(now, true, temperature);
            if (_stageIndex >= _options.LoadSteps.Length - 1)
            {
                Complete(now);
                return BuildStatus(now);
            }

            _stageIndex++;
            _stageStartedAt = now;
            _stageEndsAt = now.AddSeconds(_options.SecondsPerStage);
            _lastFanChangeAt = now;
            _missingTemperatureSamples = 0;
        }

        return BuildStatus(now);
    }

    public CurveCalibrationStatus Cancel(DateTime now)
    {
        if (!IsActive) return BuildStatus(now);
        _phase = CurveCalibrationPhase.Cancelled;
        _finishedAt = now;
        _failureReason = "Calibración cancelada por el usuario.";
        _result = BuildResult(now, CurveCalibrationPhase.Cancelled, "Cancelado",
            "Calibración cancelada; no se ha aplicado ninguna curva nueva.");
        return BuildStatus(now);
    }

    public CurveCalibrationStatus Fail(DateTime now, string reason)
    {
        if (!IsActive) return BuildStatus(now);
        RecordCurrentStage(now, false, MaxValid(_lastCpuTempC, _lastGpuTempC));
        FailInternal(now, reason);
        return BuildStatus(now);
    }

    private void UpdateFan(DateTime now, double temperature)
    {
        var target = _options.TargetTemperatureC;
        var tolerance = _options.ToleranceC;
        var sinceChange = (now - _lastFanChangeAt).TotalSeconds;
        var urgent = temperature > target + tolerance + 4.0;
        int? next = null;
        if (urgent && sinceChange >= 1.5)
        {
            next = Math.Min(FanMath.MaxPercent, _fanPercent + 15);
        }
        else if (sinceChange >= _options.FanChangeIntervalSeconds)
        {
            if (temperature > target + tolerance)
                next = Math.Min(FanMath.MaxPercent, _fanPercent + 10);
            else if (temperature < target - tolerance &&
                     (now - _stageStartedAt).TotalSeconds >= _options.MinStageSecondsForDecrease)
                next = Math.Max(FanMath.MinPercent, _fanPercent - 5);
        }

        if (next is int percent)
        {
            _fanPercent = FanMath.ClampPercent(percent);
            _lastFanChangeAt = now;
        }
    }

    private void Observe(double? cpuTempC, double? gpuTempC)
    {
        if (cpuTempC is double cpu) _peakCpuTempC = _peakCpuTempC is double peak ? Math.Max(peak, cpu) : cpu;
        if (gpuTempC is double gpu) _peakGpuTempC = _peakGpuTempC is double peak ? Math.Max(peak, gpu) : gpu;
        var max = MaxValid(cpuTempC, gpuTempC);
        if (max is null) return;
        _temperatureSamples++;
        if (cpuTempC is double c && gpuTempC is double g && g > c) _gpuDominantSamples++;
        _peakTemperatureC = _peakTemperatureC is double previous ? Math.Max(previous, max.Value) : max.Value;
    }

    private void RecordCurrentStage(DateTime now, bool met, double? temperature)
    {
        if (_options.LoadSteps.Length == 0) return;
        _stages.Add(new CurveCalibrationStageResult
        {
            LoadPercent = _options.LoadSteps[Math.Clamp(_stageIndex, 0, _options.LoadSteps.Length - 1)],
            FanPercent = _fanPercent,
            CpuTempC = _lastCpuTempC,
            GpuTempC = _lastGpuTempC,
            TemperatureC = temperature,
            DurationSeconds = Math.Max(0, (now - _stageStartedAt).TotalSeconds),
            Met = met
        });
    }

    private void Complete(DateTime now)
    {
        var curve = BuildOptimalCurve(_options, _stages);
        if (curve is null)
        {
            FailInternal(now, "No se obtuvieron puntos suficientes para construir la curva.");
            return;
        }
        _phase = CurveCalibrationPhase.Completed;
        _finishedAt = now;
        _result = BuildResult(now, CurveCalibrationPhase.Completed, "Curva obtenida", null, curve);
    }

    private void FailInternal(DateTime now, string reason)
    {
        _phase = CurveCalibrationPhase.Failed;
        _finishedAt = now;
        _failureReason = reason;
        _result = BuildResult(now, CurveCalibrationPhase.Failed, "Calibración no completada", reason);
    }

    private CurveCalibrationResult? BuildResult(
        DateTime finishedAt,
        CurveCalibrationPhase phase,
        string verdict,
        string? failure,
        IReadOnlyList<CurvePoint>? finalCurve = null)
    {
        var curve = finalCurve is null ? null : FanMath.SanitizeCurve(finalCurve);
        var notes = new List<string>();
        if (!string.IsNullOrWhiteSpace(failure)) notes.Add(failure);
        notes.Add(
            $"Objetivo {_options.TargetTemperatureC:0} °C con tolerancia ±{_options.ToleranceC:0} °C. " +
            "La temperatura de control es la mayor entre CPU y GPU, igual que la que usa la curva al aplicarse.");
        if (_temperatureSamples > 0)
        {
            notes.Add($"La GPU marcó la temperatura de control en {_gpuDominantSamples} de {_temperatureSamples} muestras.");
        }
        if (_peakGpuTempC is null)
            notes.Add("No se recibió temperatura de GPU; la calibración se basó solo en la CPU.");
        if (phase == CurveCalibrationPhase.Completed && curve is not null)
        {
            notes.Add(
                $"La curva propuesta tiene {curve.Count} puntos; se aplica al terminar y queda guardada como «Mi curva».");
            notes.Add(
                "Para que el calor de la GPU forme parte de la calibración, repite el benchmark con el juego o " +
                "una carga de GPU en marcha: la app no genera carga de GPU propia.");
        }
        return new CurveCalibrationResult
        {
            StartedAt = _startedAt,
            FinishedAt = finishedAt,
            Phase = phase,
            Options = _options.Clone(),
            Stages = _stages.ToList(),
            FinalCurve = phase == CurveCalibrationPhase.Completed && curve is not null
                ? curve
                : Array.Empty<CurvePoint>(),
            PreviousCurve = _previousCurve.Select(p => p.Clone()).ToList(),
            InitialCpuTempC = _initialCpuTempC,
            InitialGpuTempC = _initialGpuTempC,
            PeakCpuTempC = _peakCpuTempC,
            PeakGpuTempC = _peakGpuTempC,
            PeakTemperatureC = _peakTemperatureC,
            GpuDominantSamples = _gpuDominantSamples,
            TemperatureSamples = _temperatureSamples,
            Verdict = verdict,
            Notes = string.Join(" ", notes),
            TargetReached = phase == CurveCalibrationPhase.Completed && curve is not null
        };
    }

    public CurveCalibrationStatus BuildStatus(DateTime now)
    {
        double elapsed;
        double progress;
        double stageRemaining = 0;
        double totalRemaining = 0;
        int stageIndex = _stageIndex;
        int load = 0;
        if (IsActive)
        {
            elapsed = Math.Max(0, (now - _startedAt).TotalSeconds);
            var stageElapsed = Math.Max(0, (now - _stageStartedAt).TotalSeconds);
            var stageFraction = Math.Clamp(stageElapsed / Math.Max(1, _options.SecondsPerStage), 0.0, 1.0);
            progress = (_stageIndex + stageFraction) / Math.Max(1, _options.LoadSteps.Length);
            stageRemaining = Math.Max(0, (_stageEndsAt - now).TotalSeconds);
            totalRemaining = stageRemaining +
                             Math.Max(0, _options.LoadSteps.Length - _stageIndex - 1) * _options.SecondsPerStage;
            load = _options.LoadSteps.Length > 0
                ? _options.LoadSteps[Math.Clamp(_stageIndex, 0, _options.LoadSteps.Length - 1)]
                : 0;
        }
        else if (_phase == CurveCalibrationPhase.Idle)
        {
            elapsed = 0;
            progress = 0;
        }
        else
        {
            elapsed = _result is not null
                ? Math.Max(0, (_result.FinishedAt - _startedAt).TotalSeconds)
                : 0;
            progress = _phase == CurveCalibrationPhase.Completed
                ? 1
                : Math.Clamp(_stages.Count / (double)Math.Max(1, _options.LoadSteps.Length), 0, 1);
        }

        CurvePoint[] provisional = Array.Empty<CurvePoint>();
        if (_stages.Count > 0)
        {
            var built = BuildOptimalCurve(_options, _stages);
            if (built is not null) provisional = built.ToArray();
        }
        return new CurveCalibrationStatus
        {
            Phase = _phase,
            Options = _options.Clone(),
            StageIndex = stageIndex,
            StageCount = _options.LoadSteps.Length,
            CurrentLoadPercent = load,
            FanPercent = _fanPercent,
            ElapsedSeconds = elapsed,
            StageRemainingSeconds = stageRemaining,
            TotalRemainingSeconds = totalRemaining,
            Progress = progress,
            LatestCpuTempC = _lastCpuTempC,
            LatestGpuTempC = _lastGpuTempC,
            LatestTemperatureC = MaxValid(_lastCpuTempC, _lastGpuTempC),
            PeakTemperatureC = _peakTemperatureC,
            CompletedStages = _stages.Where(s => s.Met).Select(CloneStage).ToList(),
            ProvisionalCurve = provisional.Select(p => p.Clone()).ToList(),
            Result = _result,
            StageLabel = load > 0 && _options.LoadSteps.Length > 0
                ? $"Fase {Math.Min(_stageIndex + 1, _options.LoadSteps.Length)} de {_options.LoadSteps.Length} · {load} % de CPU"
                : string.Empty
        };
    }

    private static CurveCalibrationStageResult CloneStage(CurveCalibrationStageResult stage) => new()
    {
        LoadPercent = stage.LoadPercent,
        FanPercent = stage.FanPercent,
        CpuTempC = stage.CpuTempC,
        GpuTempC = stage.GpuTempC,
        TemperatureC = stage.TemperatureC,
        DurationSeconds = stage.DurationSeconds,
        Met = stage.Met
    };

    /// <summary>
    /// Construye una curva monótona a partir de los puntos medidos. Añade un
    /// ancla silenciosa en 40 °C (30 %) si la medida más fría está por encima y
    /// una rampa de protección hasta el 100 % por encima del objetivo.
    /// </summary>
    public static List<CurvePoint>? BuildOptimalCurve(
        CurveCalibrationOptions options,
        IEnumerable<CurveCalibrationStageResult> stages)
    {
        var points = new List<CurvePoint>();
        foreach (var stage in stages)
        {
            if (!stage.Met || stage.TemperatureC is not double temperature) continue;
            points.Add(new CurvePoint(
                (int)Math.Round(temperature, MidpointRounding.AwayFromZero),
                FanMath.ClampPercent(stage.FanPercent)));
        }
        if (points.Count == 0) return null;

        var minimumTemp = points.Min(p => p.Temperature);
        var maximumTemp = points.Max(p => p.Temperature);
        if (minimumTemp > 45)
            points.Add(new CurvePoint(40, FanMath.MinPercent));

        var upper = Math.Clamp(
            Math.Max((int)Math.Ceiling(options.TargetTemperatureC) + 5, maximumTemp + 5),
            FanMath.MinCurveTemp,
            FanMath.MaxCurveTemp);
        if (upper <= maximumTemp) upper = Math.Min(FanMath.MaxCurveTemp, maximumTemp + 1);
        points.Add(new CurvePoint(upper, FanMath.MaxPercent));

        var curve = FanMath.SanitizeCurve(points);
        return curve.Count >= FanMath.MinCurvePoints ? curve : null;
    }

    private static double? MaxValid(double? cpuTempC, double? gpuTempC)
    {
        double? max = null;
        if (cpuTempC is double cpu && cpu is > 0 and < 130)
            max = cpu;
        if (gpuTempC is double gpu && gpu is > 0 and < 130 && (max is null || gpu > max))
            max = gpu;
        return max;
    }
}
