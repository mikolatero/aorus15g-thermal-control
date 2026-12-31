namespace Aorus15GThermal.Core;

/// <summary>
/// Thread-safe thermal supervisor. It owns the WMI plan execution, the
/// temperature→speed curve, the thermal guard and the safety fallbacks.
/// </summary>
public sealed class ThermalController : IDisposable
{
    public const int GuardHotSamples = 2;
    public const int GuardCoolSamples = 10;
    public const int GuardLostSamples = 15;
    public const int CurveDownSamples = 4;
    public const int CurveLostSamples = 3;
    private const int PlanDelayMs = 30;
    private const int MaxLogEntries = 400;

    private readonly object _gate = new();
    private readonly IFirmware _firmware;
    private readonly ISensorFeed _sensors;
    private readonly ISystemStatusProvider _systemStatus;
    private readonly AppSettings _settings;
    private readonly TimeSpan _pollInterval;
    private readonly int _historyLimit;
    private readonly List<HistoryPoint> _history = new();
    private readonly List<LogEntry> _logs = new();
    private readonly HashSet<string> _warnedOptional = new(StringComparer.OrdinalIgnoreCase);
    private readonly CancellationTokenSource _cts = new();

    private Task? _loopTask;
    private bool _started;
    private bool _shutdown;
    private FanMode _mode = FanMode.Normal;
    private bool _guardActive;
    private bool _curveFallback;
    private bool _hotkeyOverride;
    private FanMode? _hotkeyPreviousMode;
    private DateTime? _temporaryMaxUntil;
    private readonly ThermalTestRunner _thermalTest = new();
    private bool _thermalTestActive;
    private readonly CurveCalibrationRunner _curveCalibration = new();
    private bool _curveCalibrationActive;
    private int _calibrationFanPercent = 50;
    private FanMode _calibrationPreviousMode = FanMode.Normal;
    private readonly Func<DateTime> _now;
    private bool _autoInitialized;
    private PowerLineStatus _lastPower = PowerLineStatus.Unknown;
    private PowerLineStatus _currentPower = PowerLineStatus.Unknown;
    private string? _activeGameRuleExe;
    private FanMode? _activeGameRuleMode;
    private FanMode? _preGameMode;
    private bool _userChangedDuringGame;
    private int _hotCount;
    private int _coolCount;
    private int _guardLostCount;
    private int _curveDownCount;
    private int _curveLostCount;
    private int? _curveCurrentPercent;
    private int? _commandedPercent;
    private SensorFrame? _lastFrame;
    private SensorSnapshot? _snapshot;
    private ThermalState _state = new();
    private string _lastMessage = "Inicializando…";
    private DateTime _lastCurveErrorLog = DateTime.MinValue;

    public ThermalController(
        IFirmware firmware,
        ISensorFeed sensors,
        AppSettings settings,
        TimeSpan? pollInterval = null,
        int historyLimit = 300,
        ISystemStatusProvider? systemStatus = null,
        Func<DateTime>? clock = null)
    {
        _firmware = firmware ?? throw new ArgumentNullException(nameof(firmware));
        _sensors = sensors ?? throw new ArgumentNullException(nameof(sensors));
        _systemStatus = systemStatus ?? new NullSystemStatusProvider();
        _now = clock ?? (() => DateTime.Now);
        _settings = settings?.Clone() ?? new AppSettings();
        _settings.FixedPercent = FanMath.ClampPercent(_settings.FixedPercent);
        _settings.CappedAutoPercent = FanMath.ClampPercent(_settings.CappedAutoPercent);
        _settings.Curve = FanMath.SanitizeCurve(_settings.Curve);
        _settings.GuardThreshold = Math.Clamp(_settings.GuardThreshold, 75, 100);
        _settings.GameRules = SanitizeRules(_settings.GameRules);
        if (_settings.HotkeyMaxDurationMinutes is not (0 or 5 or 10 or 15 or 30)) _settings.HotkeyMaxDurationMinutes = 0;
        if (_settings.ThermalTestSeconds is not (30 or 60 or 180)) _settings.ThermalTestSeconds = 60;
        if (_settings.AcProfile is FanMode ac && !Enum.IsDefined(ac)) _settings.AcProfile = null;
        if (_settings.BatteryProfile is FanMode battery && !Enum.IsDefined(battery)) _settings.BatteryProfile = null;
        _pollInterval = pollInterval ?? TimeSpan.FromSeconds(2);
        _historyLimit = Math.Max(30, historyLimit);
    }

    public event Action<SensorSnapshot, ThermalState>? Tick;
    public event Action<ThermalState>? StateChanged;
    public event Action<LogEntry>? LogAdded;
    public event Action<ThermalState, string>? TemporaryMaxExpired;
    public event Action<ThermalTestStatus>? ThermalTestUpdated;
    public event Action<CurveCalibrationStatus>? CurveCalibrationUpdated;

    public bool IsSimulation => _firmware.IsSimulation;
    public ThermalState State => _state;
    public SensorSnapshot? Snapshot => _snapshot;
    public IFirmware Firmware => _firmware;
    public bool IsThermalTestActive
    {
        get
        {
            lock (_gate) return _thermalTestActive;
        }
    }

    public ThermalTestStatus GetThermalTestStatus()
    {
        lock (_gate) return _thermalTest.BuildStatus(DateTime.Now);
    }

    public ThermalTestResult? CurrentThermalTestResult
    {
        get
        {
            lock (_gate) return _thermalTest.Result;
        }
    }

    public bool IsCurveCalibrationActive
    {
        get
        {
            lock (_gate) return _curveCalibrationActive;
        }
    }

    public CurveCalibrationStatus GetCurveCalibrationStatus()
    {
        lock (_gate) return _curveCalibration.BuildStatus(_now());
    }

    public CurveCalibrationResult? CurrentCurveCalibrationResult
    {
        get
        {
            lock (_gate) return _curveCalibration.Result;
        }
    }

    public IReadOnlyList<HistoryPoint> History
    {
        get
        {
            lock (_gate) return _history.ToList();
        }
    }

    public IReadOnlyList<LogEntry> Logs
    {
        get
        {
            lock (_gate) return _logs.ToList();
        }
    }

    public AppSettings SnapshotSettings()
    {
        lock (_gate) return _settings.Clone();
    }

    /// <summary>Applies the safe Normal profile and starts the polling worker.</summary>
    public void Start(bool runLoop = true)
    {
        ThermalState state;
        lock (_gate)
        {
            if (_started) return;
            _started = true;
            _mode = FanMode.Normal;
            _guardActive = false;
            _curveFallback = false;
            _hotkeyOverride = false;
            _hotkeyPreviousMode = null;
            _temporaryMaxUntil = null;
            _thermalTestActive = false;
            _curveCalibrationActive = false;
            _calibrationFanPercent = 50;
            _calibrationPreviousMode = FanMode.Normal;
            _autoInitialized = false;
            _lastPower = PowerLineStatus.Unknown;
            _activeGameRuleExe = null;
            _activeGameRuleMode = null;
            _preGameMode = null;
            _userChangedDuringGame = false;
            _commandedPercent = null;

            var plan = ExecutePlan(FanMath.BuildPlan(FanMode.Normal));
            if (plan.Ok)
            {
                WarnOptional(plan);
                _lastMessage = "Perfil Normal aplicado al iniciar.";
                AddLog(LogLevel.Success, "Perfil Normal aplicado al iniciar; ventiladores bajo control automático del firmware.");
            }
            else
            {
                _lastMessage = "No se pudo aplicar Normal: " + DescribeErrors(plan.EssentialErrors);
                AddLog(LogLevel.Error, _lastMessage);
            }
            _state = BuildState();
            state = _state;
        }
        StateChanged?.Invoke(state);

        if (runLoop)
            _loopTask = Task.Run(() => LoopAsync(_cts.Token));
    }

    private async Task LoopAsync(CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    PollOnce();
                }
                catch (Exception ex)
                {
                    AddLog(LogLevel.Error, "Bucle térmico: " + ex.Message);
                }

                await Task.Delay(_pollInterval, token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    /// <summary>
    /// Reads sensors once and runs the guard/curve state machine. The worker
    /// calls this every two seconds; diagnostics and tests can call it directly.
    /// </summary>
    public void PollOnce()
    {
        SensorSnapshot? snapshot;
        ThermalState state;
        ThermalState? expiredState = null;
        string? expiredMessage = null;
        ThermalTestStatus? testUpdate = null;
        CurveCalibrationStatus? calibrationUpdate = null;
        bool changed;

        lock (_gate)
        {
            if (_shutdown) return;

            FirmwareReadings firmwareReadings;
            try
            {
                firmwareReadings = _firmware.ReadSensors();
            }
            catch (Exception ex)
            {
                firmwareReadings = new FirmwareReadings { PrimaryError = ex.Message };
                firmwareReadings.Errors.Add(ex.Message);
            }

            SensorFrame frame;
            try
            {
                frame = _sensors.Read(firmwareReadings);
            }
            catch (Exception ex)
            {
                frame = new SensorFrame { Source = "Sensores no disponibles" };
                AddLog(LogLevel.Warning, "Lectura de sensores: " + ex.Message);
            }

            var now = _now();
            _lastFrame = frame;
            snapshot = new SensorSnapshot { Timestamp = now, Frame = frame };
            _snapshot = snapshot;

            var power = PowerLineStatus.Unknown;
            try
            {
                power = _systemStatus.IsOnAcPower() is bool onAc
                    ? (onAc ? PowerLineStatus.Ac : PowerLineStatus.Battery)
                    : PowerLineStatus.Unknown;
            }
            catch
            {
            }
            _currentPower = power;
            string? foreground = null;
            try
            {
                foreground = NormalizeExecutable(_systemStatus.GetForegroundExecutableName());
            }
            catch
            {
            }

            var before = Signature(_state);
            if (_started && !_shutdown)
            {
                if (_hotkeyOverride && _temporaryMaxUntil is DateTime until && now >= until)
                {
                    var restore = RestoreHotkeyModeLocked();
                    if (restore.Outcome == HotkeyToggleOutcome.Restored)
                    {
                        _lastMessage = $"Máximo temporal finalizado; perfil {FanModes.Label(_mode)} restaurado.";
                        AddLog(LogLevel.Info, _lastMessage);
                        expiredMessage = _lastMessage;
                        expiredState = BuildState();
                    }
                    else
                    {
                        _temporaryMaxUntil = null;
                    }
                }

                if (_curveCalibrationActive)
                {
                    if (!_firmware.IsAvailable)
                    {
                        calibrationUpdate = _curveCalibration.Fail(
                            now, "Se perdió la conexión con el firmware; el benchmark se detuvo.");
                        _curveCalibrationActive = false;
                        ApplyNormalFallback("Calibración detenida; perfil Normal restaurado");
                    }
                    else
                    {
                        calibrationUpdate = ProcessCurveCalibrationLocked(now, frame);
                    }
                }
                else if (_firmware.IsAvailable)
                {
                    RunAutomation(power, foreground);
                    RunThermalLogic(frame);
                }

                if (_thermalTestActive)
                {
                    testUpdate = _thermalTest.AddSample(snapshot, BuildState());
                    if (!_thermalTest.IsActive)
                    {
                        _thermalTestActive = false;
                        var result = testUpdate.Result;
                        if (result is not null)
                        {
                            _lastMessage = $"Test térmico finalizado: {result.Verdict}.";
                            var level = result.Verdict is "Revisar refrigeración" or "Temperatura alta"
                                ? LogLevel.Warning
                                : LogLevel.Success;
                            AddLog(level, _lastMessage);
                        }
                    }
                }
            }

            _history.Add(new HistoryPoint
            {
                Timestamp = now,
                CpuTemp = frame.CpuTemp,
                GpuTemp = frame.GpuTemp,
                Fan1Rpm = frame.Fan1Rpm,
                Fan2Rpm = frame.Fan2Rpm,
                CommandedPercent = EffectivePercent()
            });
            while (_history.Count > _historyLimit) _history.RemoveAt(0);

            _state = BuildState();
            state = _state;
            changed = before != Signature(state);
        }

        Tick?.Invoke(snapshot, state);
        if (changed) StateChanged?.Invoke(state);
        if (testUpdate is not null) ThermalTestUpdated?.Invoke(testUpdate);
        if (expiredState is not null && expiredMessage is not null)
            TemporaryMaxExpired?.Invoke(expiredState, expiredMessage);
        if (calibrationUpdate is not null) CurveCalibrationUpdated?.Invoke(calibrationUpdate);
    }

    private void RunThermalLogic(SensorFrame frame)
    {
        // Mientras Fn+F1 mantiene el 100 % temporal, ni la curva ni el guardián
        // deben enviar órdenes adicionales.
        if (_hotkeyOverride) return;

        var temp = frame.MaxTemp;
        if (_guardActive)
        {
            ProcessGuardActive(temp);
            return;
        }

        if (_settings.GuardEnabled && _mode != FanMode.Turbo && temp is double maxTemp)
        {
            if (maxTemp >= _settings.GuardThreshold)
            {
                _hotCount++;
                if (_hotCount >= GuardHotSamples)
                {
                    TriggerGuard(maxTemp);
                    return;
                }
            }
            else
            {
                _hotCount = 0;
            }
        }
        else
        {
            _hotCount = 0;
        }

        if (_mode == FanMode.Curve)
            ProcessCurve(temp);
    }

    private void TriggerGuard(double temp)
    {
        var result = ExecutePlan(FanMath.BuildPlan(FanMode.Turbo));
        if (result.Ok)
        {
            WarnOptional(result);
            _guardActive = true;
            _hotCount = 0;
            _coolCount = 0;
            _guardLostCount = 0;
            _curveFallback = false;
            _commandedPercent = 100;
            _lastMessage = $"Guardián térmico: {temp:0} °C → ventiladores al 100 %.";
            AddLog(LogLevel.Warning, $"{_lastMessage} Se liberará al bajar de {ReleaseTemperature()} °C.");
        }
        else
        {
            _hotCount = 0;
            _lastMessage = "Guardián térmico: no se pudo activar el 100 %: " + DescribeErrors(result.EssentialErrors);
            AddLog(LogLevel.Error, _lastMessage);
        }
    }

    private void ProcessGuardActive(double? temp)
    {
        if (!_settings.GuardEnabled)
        {
            ReleaseGuard("protección desactivada");
            return;
        }

        if (temp is null)
        {
            _guardLostCount++;
            if (_guardLostCount >= GuardLostSamples)
                ApplyNormalFallback("Guardián térmico sin temperatura fiable; perfil Normal restaurado");
            return;
        }

        _guardLostCount = 0;
        if (temp.Value <= ReleaseTemperature())
        {
            _coolCount++;
            if (_coolCount >= GuardCoolSamples)
                ReleaseGuard($"temperatura por debajo de {ReleaseTemperature()} °C");
        }
        else
        {
            _coolCount = 0;
        }
    }

    private int ReleaseTemperature() => Math.Max(45, _settings.GuardThreshold - FanMath.GuardHysteresis);

    private void ReleaseGuard(string reason)
    {
        var mode = _mode;
        int? target = mode switch
        {
            FanMode.Fixed => FanMath.ClampPercent(_settings.FixedPercent),
            FanMode.CappedAuto => FanMath.ClampPercent(_settings.CappedAutoPercent),
            FanMode.Curve when _lastFrame?.MaxTemp is double t => FanMath.Interpolate(_settings.Curve, t),
            _ => null
        };

        if (mode == FanMode.Curve && target is null)
        {
            ApplyNormalFallback("Guardián térmico sin sensores; perfil Normal restaurado");
            return;
        }

        var result = ExecutePlan(FanMath.BuildPlan(mode, target ?? _settings.FixedPercent));
        if (!result.Ok)
        {
            _lastMessage = "No se pudo salir del guardián: " + DescribeErrors(result.EssentialErrors);
            AddLog(LogLevel.Error, _lastMessage);
            return;
        }

        WarnOptional(result);
        _guardActive = false;
        _hotCount = 0;
        _coolCount = 0;
        _guardLostCount = 0;
        _curveDownCount = 0;
        _curveLostCount = 0;
        _curveFallback = false;
        _curveCurrentPercent = mode == FanMode.Curve ? target : null;
        _commandedPercent = mode switch
        {
            FanMode.Fixed or FanMode.CappedAuto or FanMode.Curve => target,
            FanMode.Turbo => 100,
            _ => null
        };
        _lastMessage = $"Guardián térmico liberado ({reason}); perfil {FanModes.Label(mode)} restaurado.";
        AddLog(LogLevel.Success, _lastMessage);
    }

    private void ProcessCurve(double? temp)
    {
        if (_curveFallback)
        {
            if (temp is null) return;
            _curveFallback = false;
            _curveCurrentPercent = null;
            _curveDownCount = 0;
            _curveLostCount = 0;
            AddLog(LogLevel.Success, "Sensores disponibles de nuevo; reanudando «Mi curva».");
        }

        if (temp is null)
        {
            _curveLostCount++;
            if (_curveLostCount >= CurveLostSamples && !_curveFallback)
            {
                _curveFallback = true;
                var result = ExecutePlan(FanMath.BuildPlan(FanMode.Normal));
                if (result.Ok)
                {
                    _commandedPercent = null;
                    _curveCurrentPercent = null;
                    _lastMessage = "Mi curva pausada: sin temperatura fiable. Firmware en perfil Normal.";
                    AddLog(LogLevel.Warning, _lastMessage);
                }
                else
                {
                    _lastMessage = "Mi curva sin sensores y sin poder restaurar Normal: " + DescribeErrors(result.EssentialErrors);
                    AddLog(LogLevel.Error, _lastMessage);
                }
            }
            return;
        }

        _curveLostCount = 0;
        var target = FanMath.Interpolate(_settings.Curve, temp.Value);
        if (_curveCurrentPercent is null)
        {
            SendCurve(target, temp.Value, "curva iniciada");
            return;
        }

        if (target > _curveCurrentPercent)
        {
            SendCurve(target, temp.Value, "subida inmediata");
        }
        else if (target < _curveCurrentPercent)
        {
            _curveDownCount++;
            if (_curveDownCount >= CurveDownSamples)
                SendCurve(target, temp.Value, "bajada suavizada");
        }
        else
        {
            _curveDownCount = 0;
        }
    }

    private void SendCurve(int target, double temp, string why)
    {
        var result = ExecutePlan(FanMath.BuildPlan(FanMode.Curve, target));
        if (!result.Ok)
        {
            if (DateTime.Now - _lastCurveErrorLog > TimeSpan.FromSeconds(30))
            {
                _lastCurveErrorLog = DateTime.Now;
                _lastMessage = "Curva: " + DescribeErrors(result.EssentialErrors);
                AddLog(LogLevel.Error, _lastMessage);
            }
            return;
        }

        WarnOptional(result);
        _curveCurrentPercent = target;
        _curveDownCount = 0;
        _commandedPercent = target;
        _lastMessage = $"Curva: {temp:0} °C → {target} % ({why}).";
        AddLog(LogLevel.Info, _lastMessage);
    }

    private void ApplyNormalFallback(string reason)
    {
        var result = ExecutePlan(FanMath.BuildPlan(FanMode.Normal));
        if (result.Ok)
        {
            _mode = FanMode.Normal;
            _guardActive = false;
            _curveFallback = false;
            _commandedPercent = null;
            _curveCurrentPercent = null;
            _hotCount = 0;
            _coolCount = 0;
            _guardLostCount = 0;
            _curveLostCount = 0;
            _curveDownCount = 0;
            _lastMessage = reason + ".";
            AddLog(LogLevel.Warning, _lastMessage);
        }
        else
        {
            _lastMessage = "Fallo de seguridad: no se pudo restaurar Normal: " + DescribeErrors(result.EssentialErrors);
            AddLog(LogLevel.Error, _lastMessage);
        }
    }

    /// <summary>
    /// Applies a user-selected profile. Profile state only changes when every
    /// essential firmware call succeeds; a failed manual apply tries to recover Normal.
    /// </summary>
    public bool RequestMode(FanMode mode, int? percent = null, string? origin = null)
    {
        ThermalState state;
        bool ok;

        lock (_gate)
        {
            if (_shutdown) return false;
            if (_thermalTestActive)
            {
                _lastMessage = "Test térmico en curso; espera a que termine o detén el test para cambiar de perfil.";
                AddLog(LogLevel.Warning, _lastMessage);
                _state = BuildState();
                state = _state;
                ok = false;
                goto Done;
            }
            if (_curveCalibrationActive)
            {
                _lastMessage = "Calibración de curva en curso; detenla o espera a que termine para cambiar de perfil.";
                AddLog(LogLevel.Warning, _lastMessage);
                _state = BuildState();
                state = _state;
                ok = false;
                goto Done;
            }

            int? target = null;
            if (mode == FanMode.Fixed)
            {
                target = FanMath.ClampPercent(percent ?? _settings.FixedPercent);
            }
            else if (mode == FanMode.CappedAuto)
            {
                target = FanMath.ClampPercent(percent ?? _settings.CappedAutoPercent);
            }
            else if (mode == FanMode.Curve)
            {
                if (_lastFrame?.MaxTemp is not double nowTemp)
                {
                    _lastMessage = "No hay temperatura fiable; no se activa «Mi curva». Se mantiene el perfil actual.";
                    AddLog(LogLevel.Warning, _lastMessage);
                    _state = BuildState();
                    state = _state;
                    ok = false;
                    goto Done;
                }
                target = FanMath.Interpolate(_settings.Curve, nowTemp);
            }

            var plan = FanMath.BuildPlan(mode, target ?? _settings.FixedPercent);
            var result = ExecutePlan(plan);
            if (result.Ok)
            {
                WarnOptional(result);
                _mode = mode;
                _guardActive = false;
                _curveFallback = false;
                _hotkeyOverride = false;
                _hotkeyPreviousMode = null;
                _temporaryMaxUntil = null;
                _hotCount = 0;
                _coolCount = 0;
                _guardLostCount = 0;
                _curveDownCount = 0;
                _curveLostCount = 0;

                if (mode == FanMode.Fixed) _settings.FixedPercent = target!.Value;
                if (mode == FanMode.CappedAuto) _settings.CappedAutoPercent = target!.Value;
                _curveCurrentPercent = mode == FanMode.Curve ? target : null;
                _commandedPercent = mode switch
                {
                    FanMode.Fixed or FanMode.CappedAuto or FanMode.Curve => target,
                    FanMode.Turbo => 100,
                    _ => null
                };

                _lastMessage = mode switch
                {
                    FanMode.Fixed => $"Perfil Manual aplicado: {target} % ({FanMath.DutyFromPercent(target!.Value)}/229).",
                    FanMode.CappedAuto => $"Perfil Auto limitado aplicado: techo {target} %.",
                    FanMode.Curve => $"Perfil «Mi curva» activo: {target} % según la temperatura actual.",
                    FanMode.Turbo => "Perfil Turbo aplicado: ventiladores al 100 %.",
                    _ => $"Perfil {FanModes.Label(mode)} aplicado."
                };
                AddLog(LogLevel.Success, _lastMessage);
                if (origin is not null)
                {
                    _lastMessage = $"Automático · {origin}: perfil {FanModes.Label(mode)}.";
                    AddLog(LogLevel.Info, _lastMessage);
                }
                else if (_activeGameRuleExe is not null)
                {
                    _userChangedDuringGame = true;
                }
                ok = true;
            }
            else
            {
                _lastMessage = $"No se pudo aplicar {FanModes.Label(mode)}: " + DescribeErrors(result.EssentialErrors);
                AddLog(LogLevel.Error, _lastMessage);
                ok = false;

                if (mode != FanMode.Normal)
                {
                    var recovery = ExecutePlan(FanMath.BuildPlan(FanMode.Normal));
                    if (recovery.Ok)
                    {
                        _mode = FanMode.Normal;
                        _guardActive = false;
                        _curveFallback = false;
                        _hotkeyOverride = false;
                        _hotkeyPreviousMode = null;
                        _temporaryMaxUntil = null;
                        _curveCurrentPercent = null;
                        _commandedPercent = null;
                        _lastMessage += " · Se restauró el perfil Normal.";
                        AddLog(LogLevel.Warning, "La orden falló; se restauró el perfil Normal por seguridad.");
                    }
                    else
                    {
                        AddLog(LogLevel.Error, "La recuperación a Normal también falló: " + DescribeErrors(recovery.EssentialErrors));
                    }
                }
            }

            _state = BuildState();
            state = _state;
        }

    Done:
        StateChanged?.Invoke(state);
        return ok;
    }

    /// <summary>
    /// Fn+F1: aplica 100 % temporal y, en una segunda pulsación, restaura el
    /// perfil que estuviera seleccionado. No cambia los ajustes persistentes.
    /// </summary>
    public HotkeyToggleResult ToggleMaxFanHotkey()
    {
        ThermalState state;
        HotkeyToggleResult result;
        lock (_gate)
        {
            if (_shutdown)
                return new HotkeyToggleResult { Outcome = HotkeyToggleOutcome.Failed, Message = "La aplicación se está cerrando." };

            if (_hotkeyOverride)
            {
                result = RestoreHotkeyModeLocked();
            }
            else
            {
                result = ApplyTemporaryMaxLocked(_settings.HotkeyMaxDurationMinutes, viaHotkey: true);
            }

            _state = BuildState();
            state = _state;
        }
        StateChanged?.Invoke(state);
        return result;
    }

    /// <summary>
    /// Activa o reprograma el máximo temporal con una duración concreta.
    /// 0 significa "hasta que se cancele o se vuelva a pulsar Fn+F1".
    /// </summary>
    public HotkeyToggleResult ActivateTemporaryMax(int minutes)
    {
        if (minutes is not (0 or 5 or 10 or 15 or 30)) minutes = 0;
        ThermalState state;
        HotkeyToggleResult result;
        lock (_gate)
        {
            if (_shutdown)
                return new HotkeyToggleResult { Outcome = HotkeyToggleOutcome.Failed, Message = "La aplicación se está cerrando." };
            result = ApplyTemporaryMaxLocked(minutes, viaHotkey: false);
            _state = BuildState();
            state = _state;
        }
        StateChanged?.Invoke(state);
        return result;
    }

    private HotkeyToggleResult ApplyTemporaryMaxLocked(int minutes, bool viaHotkey)
    {
        if (_thermalTestActive)
        {
            _lastMessage = "Máximo temporal: hay un test térmico en curso.";
            AddLog(LogLevel.Info, _lastMessage);
            return new HotkeyToggleResult { Outcome = HotkeyToggleOutcome.NoChange, Message = _lastMessage };
        }
        if (_curveCalibrationActive)
        {
            _lastMessage = "Máximo temporal: hay una calibración de curva en curso.";
            AddLog(LogLevel.Info, _lastMessage);
            return new HotkeyToggleResult { Outcome = HotkeyToggleOutcome.NoChange, Message = _lastMessage };
        }
        if (_guardActive)
        {
            _lastMessage = "El guardián térmico ya está forzando el 100 %.";
            AddLog(LogLevel.Info, _lastMessage);
            return new HotkeyToggleResult { Outcome = HotkeyToggleOutcome.NoChange, Message = _lastMessage };
        }
        if (_mode == FanMode.Turbo)
        {
            _lastMessage = "El perfil Turbo ya está al 100 %.";
            AddLog(LogLevel.Info, _lastMessage);
            return new HotkeyToggleResult { Outcome = HotkeyToggleOutcome.NoChange, Message = _lastMessage };
        }

        _temporaryMaxUntil = minutes > 0 ? DateTime.Now.AddMinutes(minutes) : null;
        if (_hotkeyOverride)
        {
            _lastMessage = _temporaryMaxUntil is DateTime updatedUntil
                ? $"Máximo temporal ampliado: {minutes} min (hasta las {updatedUntil:HH:mm})."
                : "Máximo temporal sin límite de tiempo; vuelve a pulsar Fn+F1 o elige Cancelar para restaurar.";
            AddLog(LogLevel.Info, _lastMessage);
            return new HotkeyToggleResult { Outcome = HotkeyToggleOutcome.Activated, Message = _lastMessage };
        }

        var plan = ExecutePlan(FanMath.BuildPlan(FanMode.Turbo));
        if (!plan.Ok)
        {
            _temporaryMaxUntil = null;
            _lastMessage = "No se pudo forzar el 100 %: " + DescribeErrors(plan.EssentialErrors);
            AddLog(LogLevel.Error, _lastMessage);
            return new HotkeyToggleResult { Outcome = HotkeyToggleOutcome.Failed, Message = _lastMessage };
        }

        WarnOptional(plan);
        _hotkeyPreviousMode = _mode;
        _hotkeyOverride = true;
        _guardActive = false;
        _curveFallback = false;
        _curveCurrentPercent = null;
        _commandedPercent = 100;
        _hotCount = 0;
        _coolCount = 0;
        _guardLostCount = 0;
        _curveDownCount = 0;
        _curveLostCount = 0;
        if (minutes > 0)
        {
            _lastMessage = viaHotkey
                ? $"Fn+F1: ventiladores al 100 % durante {minutes} min. Pulsa Fn+F1 otra vez para volver antes a {FanModes.Label(_mode)}."
                : $"Máximo temporal activado durante {minutes} min. Se restaurará {FanModes.Label(_mode)} al terminar.";
        }
        else
        {
            _lastMessage = viaHotkey
                ? $"Fn+F1: ventiladores al 100 % temporal. Pulsa Fn+F1 otra vez para volver a {FanModes.Label(_mode)}."
                : $"Máximo temporal activado hasta que lo canceles. Se restaurará {FanModes.Label(_mode)}.";
        }
        AddLog(LogLevel.Warning, _lastMessage);
        return new HotkeyToggleResult { Outcome = HotkeyToggleOutcome.Activated, Message = _lastMessage };
    }

    private HotkeyToggleResult RestoreHotkeyModeLocked()
    {
        var previous = _hotkeyPreviousMode ?? FanMode.Normal;
        int? target = previous switch
        {
            FanMode.Fixed => FanMath.ClampPercent(_settings.FixedPercent),
            FanMode.CappedAuto => FanMath.ClampPercent(_settings.CappedAutoPercent),
            FanMode.Curve when _lastFrame?.MaxTemp is double temp => FanMath.Interpolate(_settings.Curve, temp),
            _ => null
        };

        if (previous == FanMode.Curve && target is null)
        {
            var normal = ExecutePlan(FanMath.BuildPlan(FanMode.Normal));
            if (normal.Ok)
            {
                _mode = FanMode.Normal;
                ResetAfterHotkey();
                _lastMessage = "Fn+F1: sin temperatura fiable para la curva; se restauró el perfil Normal.";
                AddLog(LogLevel.Warning, _lastMessage);
                return new HotkeyToggleResult { Outcome = HotkeyToggleOutcome.Restored, Message = _lastMessage };
            }
            _lastMessage = "Fn+F1: no se pudo restaurar Normal: " + DescribeErrors(normal.EssentialErrors);
            AddLog(LogLevel.Error, _lastMessage);
            return new HotkeyToggleResult { Outcome = HotkeyToggleOutcome.Failed, Message = _lastMessage };
        }

        var plan = ExecutePlan(FanMath.BuildPlan(previous, target ?? _settings.FixedPercent));
        if (!plan.Ok)
        {
            // Si falla la vuelta, se mantiene el 100 % temporal por seguridad.
            _lastMessage = $"Fn+F1: no se pudo restaurar {FanModes.Label(previous)}; se mantiene el 100 %: " + DescribeErrors(plan.EssentialErrors);
            AddLog(LogLevel.Error, _lastMessage);
            return new HotkeyToggleResult { Outcome = HotkeyToggleOutcome.Failed, Message = _lastMessage };
        }

        WarnOptional(plan);
        _mode = previous;
        _hotkeyOverride = false;
        _hotkeyPreviousMode = null;
        _temporaryMaxUntil = null;
        _guardActive = false;
        _curveFallback = false;
        _hotCount = 0;
        _coolCount = 0;
        _guardLostCount = 0;
        _curveDownCount = 0;
        _curveLostCount = 0;
        _curveCurrentPercent = previous == FanMode.Curve ? target : null;
        _commandedPercent = previous switch
        {
            FanMode.Fixed or FanMode.CappedAuto or FanMode.Curve => target,
            FanMode.Turbo => 100,
            _ => null
        };
        _lastMessage = $"Fn+F1: perfil {FanModes.Label(previous)} restaurado.";
        AddLog(LogLevel.Success, _lastMessage);
        return new HotkeyToggleResult { Outcome = HotkeyToggleOutcome.Restored, Message = _lastMessage };
    }

    private void ResetAfterHotkey()
    {
        _hotkeyOverride = false;
        _hotkeyPreviousMode = null;
        _temporaryMaxUntil = null;
        _guardActive = false;
        _curveFallback = false;
        _hotCount = 0;
        _coolCount = 0;
        _guardLostCount = 0;
        _curveDownCount = 0;
        _curveLostCount = 0;
        _curveCurrentPercent = null;
        _commandedPercent = null;
    }

    public void UpdateCurve(IEnumerable<CurvePoint> points)
    {
        ThermalState state;
        lock (_gate)
        {
            if (_curveCalibrationActive)
            {
                _lastMessage = "Calibración de curva en curso: no se puede editar la curva hasta que termine.";
                AddLog(LogLevel.Warning, _lastMessage);
            }
            else
            {
                _settings.Curve = FanMath.SanitizeCurve(points);
            }
            _state = BuildState();
            state = _state;
        }
        StateChanged?.Invoke(state);
    }

    public void UpdateCurveCalibrationPreferences(int targetC, int stageSeconds)
    {
        lock (_gate)
        {
            if (targetC is 70 or 75 or 80 or 85) _settings.CurveCalibrationTargetC = targetC;
            if (stageSeconds is 20 or 30 or 45 or 60) _settings.CurveCalibrationStageSeconds = stageSeconds;
        }
    }

    public void UpdateGuard(bool enabled, int threshold)
    {
        ThermalState state;
        lock (_gate)
        {
            if (_curveCalibrationActive)
            {
                _lastMessage = "Calibración de curva en curso: el guardián no se puede cambiar hasta que termine.";
                AddLog(LogLevel.Warning, _lastMessage);
            }
            else
            {
                _settings.GuardEnabled = enabled;
                _settings.GuardThreshold = Math.Clamp(threshold, 75, 100);
            }
            _state = BuildState();
            state = _state;
        }
        StateChanged?.Invoke(state);
    }

    public void UpdateRestoreNormalOnExit(bool enabled)
    {
        lock (_gate) _settings.RestoreNormalOnExit = enabled;
    }

    public void UpdateMinimizeToTrayOnClose(bool enabled)
    {
        lock (_gate) _settings.MinimizeToTrayOnClose = enabled;
    }

    public void UpdateShowHud(bool enabled)
    {
        lock (_gate) _settings.ShowHud = enabled;
    }

    public void UpdateThermalLoggingEnabled(bool enabled)
    {
        lock (_gate) _settings.ThermalLoggingEnabled = enabled;
    }

    public void UpdatePowerModeLinkEnabled(bool enabled)
    {
        lock (_gate) _settings.PowerModeLinkEnabled = enabled;
    }

    public void UpdateAutoUpdateCheckEnabled(bool enabled)
    {
        lock (_gate) _settings.AutoUpdateCheckEnabled = enabled;
    }

    public void UpdateLastUpdateCheckUtc(DateTime? utc)
    {
        lock (_gate) _settings.LastUpdateCheckUtc = utc?.ToUniversalTime();
    }

    /// <summary>
    /// Actualiza los perfiles automáticos y la duración por defecto de Fn+F1.
    /// Al activar o cambiar los perfiles de energía, se reevalúa el estado actual.
    /// </summary>
    public void UpdateAutomationSettings(
        bool enabled,
        FanMode? acProfile,
        FanMode? batteryProfile,
        IEnumerable<GameProfileRule>? rules,
        int hotkeyDurationMinutes)
    {
        ThermalState state;
        lock (_gate)
        {
            if (acProfile is FanMode ac && !Enum.IsDefined(ac)) acProfile = null;
            if (batteryProfile is FanMode battery && !Enum.IsDefined(battery)) batteryProfile = null;
            _settings.AutoProfilesEnabled = enabled;
            _settings.AcProfile = acProfile;
            _settings.BatteryProfile = batteryProfile;
            _settings.GameRules = SanitizeRules(rules);
            _settings.HotkeyMaxDurationMinutes = hotkeyDurationMinutes is 0 or 5 or 10 or 15 or 30
                ? hotkeyDurationMinutes
                : 0;
            if (!enabled)
            {
                ResetAutoTrackingLocked();
            }
            else
            {
                // Fuerza una reevaluación en el siguiente ciclo para aplicar los
                // nuevos perfiles de energía si procede.
                _autoInitialized = false;
                _lastPower = PowerLineStatus.Unknown;
            }
            _state = BuildState();
            state = _state;
        }
        StateChanged?.Invoke(state);
    }

    private void ResetAutoTrackingLocked()
    {
        _autoInitialized = false;
        _lastPower = PowerLineStatus.Unknown;
        _activeGameRuleExe = null;
        _activeGameRuleMode = null;
        _preGameMode = null;
        _userChangedDuringGame = false;
    }

    private void RunAutomation(PowerLineStatus power, string? foreground)
    {
        if (!_settings.AutoProfilesEnabled || _hotkeyOverride || _thermalTestActive || _guardActive ||
            _curveCalibrationActive)
            return;

        if (!_autoInitialized)
        {
            _autoInitialized = true;
            _lastPower = power;
            if (foreground is not null)
            {
                UpdateGameRuleLocked(foreground, power);
            }
            else if (BaseProfileForPower(power) is FanMode initialMode)
            {
                ApplyAutomaticModeLocked(initialMode, "perfil automático de alimentación");
            }
            return;
        }

        var previousPower = _lastPower;
        if (foreground is not null)
            UpdateGameRuleLocked(foreground, power);

        if (_activeGameRuleExe is null && power != PowerLineStatus.Unknown && power != previousPower &&
            BaseProfileForPower(power) is FanMode baseMode)
        {
            ApplyAutomaticModeLocked(baseMode, power == PowerLineStatus.Ac
                ? "cambio a corriente alterna"
                : "cambio a batería");
        }
        _lastPower = power;
    }

    private void UpdateGameRuleLocked(string foreground, PowerLineStatus power)
    {
        var rule = _settings.GameRules.FirstOrDefault(r =>
            r.Executable.Equals(foreground, StringComparison.OrdinalIgnoreCase));
        if (rule is null)
        {
            if (_activeGameRuleExe is null) return;
            var userChanged = _userChangedDuringGame;
            var preGame = _preGameMode;
            var endedExe = _activeGameRuleExe;
            _activeGameRuleExe = null;
            _activeGameRuleMode = null;
            _preGameMode = null;
            _userChangedDuringGame = false;
            if (!userChanged)
            {
                var target = BaseProfileForPower(power) ?? preGame;
                if (target is FanMode targetMode)
                    ApplyAutomaticModeLocked(targetMode, $"fin de {endedExe}: perfil base");
            }
            return;
        }

        if (_activeGameRuleExe is null)
        {
            _preGameMode = _mode;
            _activeGameRuleExe = rule.Executable;
            _activeGameRuleMode = rule.Mode;
            _userChangedDuringGame = false;
            if (!ApplyAutomaticModeLocked(rule.Mode, $"juego detectado: {rule.Executable}"))
                _userChangedDuringGame = true;
            return;
        }

        if (!_activeGameRuleExe.Equals(rule.Executable, StringComparison.OrdinalIgnoreCase))
        {
            if (_userChangedDuringGame || _activeGameRuleMode != _mode) _preGameMode = _mode;
            _activeGameRuleExe = rule.Executable;
            _activeGameRuleMode = rule.Mode;
            _userChangedDuringGame = false;
            if (!ApplyAutomaticModeLocked(rule.Mode, $"juego detectado: {rule.Executable}"))
                _userChangedDuringGame = true;
            return;
        }

        if (!_userChangedDuringGame && _activeGameRuleMode != rule.Mode)
        {
            _activeGameRuleMode = rule.Mode;
            if (!ApplyAutomaticModeLocked(rule.Mode, $"regla actualizada: {rule.Executable}"))
                _userChangedDuringGame = true;
        }
    }

    private FanMode? BaseProfileForPower(PowerLineStatus power) => power switch
    {
        PowerLineStatus.Ac => _settings.AcProfile,
        PowerLineStatus.Battery => _settings.BatteryProfile,
        _ => null
    };

    private bool ApplyAutomaticModeLocked(FanMode mode, string reason)
    {
        if (!_settings.AutoProfilesEnabled || _hotkeyOverride || _thermalTestActive || _guardActive ||
            _curveCalibrationActive)
            return false;

        int? wanted = mode switch
        {
            FanMode.Fixed => FanMath.ClampPercent(_settings.FixedPercent),
            FanMode.CappedAuto => FanMath.ClampPercent(_settings.CappedAutoPercent),
            FanMode.Curve when _lastFrame?.MaxTemp is double temp => FanMath.Interpolate(_settings.Curve, temp),
            _ => null
        };
        if (mode == FanMode.Curve && wanted is null)
            return false; // Sin temperatura; se reintentará en el siguiente disparo, no en cada ciclo.

        var alreadyActive = _mode == mode && !_guardActive && !_curveFallback && mode switch
        {
            FanMode.Normal or FanMode.Quiet or FanMode.Gaming => _commandedPercent is null,
            FanMode.Turbo => _commandedPercent == 100,
            FanMode.Fixed or FanMode.CappedAuto or FanMode.Curve => wanted is int p && _commandedPercent == p,
            _ => false
        };
        if (alreadyActive) return true;

        return RequestMode(mode, wanted, origin: reason);
    }

    private static List<GameProfileRule> SanitizeRules(IEnumerable<GameProfileRule>? rules)
    {
        var list = new List<GameProfileRule>();
        foreach (var rule in rules ?? Enumerable.Empty<GameProfileRule>())
        {
            if (rule is null || !Enum.IsDefined(rule.Mode)) continue;
            var name = NormalizeExecutable(rule.Executable);
            if (name is null) continue;
            if (list.Any(r => r.Executable.Equals(name, StringComparison.OrdinalIgnoreCase))) continue;
            list.Add(new GameProfileRule { Executable = name, Mode = rule.Mode });
            if (list.Count >= 50) break;
        }
        return list;
    }

    private static string? NormalizeExecutable(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        try
        {
            var name = Path.GetFileName(value.Trim());
            return string.IsNullOrWhiteSpace(name) ? null : name;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>Inicia una prueba de carga de CPU y medición térmica.</summary>
    public bool StartThermalTest(int loadSeconds, out string message)
    {
        ThermalTestStatus? update = null;
        ThermalState state;
        lock (_gate)
        {
            if (_shutdown)
            {
                message = "La aplicación se está cerrando.";
                return false;
            }
            if (_thermalTestActive)
            {
                message = "Ya hay un test térmico en curso.";
                return false;
            }
            if (_curveCalibrationActive)
            {
                message = "Hay una calibración de curva en curso; detenla o espera a que termine.";
                return false;
            }
            if (_hotkeyOverride)
            {
                message = "Cancela el máximo temporal Fn+F1 antes de iniciar el test térmico.";
                return false;
            }
            if (_guardActive)
            {
                message = "El guardián térmico está activo; espera a que se libere antes de iniciar el test.";
                return false;
            }

            if (loadSeconds is not (30 or 60 or 180)) loadSeconds = 60;
            _settings.ThermalTestSeconds = loadSeconds;
            var options = new ThermalTestOptions
            {
                LoadDurationSeconds = loadSeconds,
                MaxCooldownSeconds = 60,
                ThrottleTemperatureC = 90.0,
                FrequencyDropRatio = 0.10,
                WarmupSeconds = 5
            };
            _thermalTestActive = true;
            var now = DateTime.Now;
            _lastMessage = $"Test térmico iniciado: {loadSeconds} s de carga de CPU y medición de enfriamiento.";
            AddLog(LogLevel.Info, _lastMessage);
            update = _thermalTest.Start(options, _snapshot, BuildState(), now);
            _state = BuildState();
            state = _state;
            message = _lastMessage;
        }
        StateChanged?.Invoke(state);
        if (update is not null) ThermalTestUpdated?.Invoke(update);
        return true;
    }

    public void StopThermalTest()
    {
        ThermalTestStatus? update = null;
        ThermalState state;
        lock (_gate)
        {
            if (!_thermalTestActive && !_thermalTest.IsActive) return;
            update = _thermalTest.Cancel(DateTime.Now);
            _thermalTestActive = false;
            _lastMessage = "Test térmico cancelado.";
            AddLog(LogLevel.Warning, _lastMessage);
            _state = BuildState();
            state = _state;
        }
        StateChanged?.Invoke(state);
        if (update is not null) ThermalTestUpdated?.Invoke(update);
    }

    /// <summary>
    /// Inicia el benchmark de calibración de la curva. La temperatura de
    /// control es la mayor entre CPU y GPU. El ventilador se gobierna de forma
    /// temporal por la calibración; al terminar se aplica la curva obtenida.
    /// </summary>
    public bool StartCurveCalibration(CurveCalibrationOptions options, out string message)
    {
        CurveCalibrationStatus? update = null;
        ThermalState state;
        bool ok = false;
        lock (_gate)
        {
            if (_shutdown)
            {
                message = "La aplicación se está cerrando.";
                return false;
            }
            if (_curveCalibrationActive)
            {
                message = "Ya hay una calibración de curva en curso.";
                return false;
            }
            if (_thermalTestActive)
            {
                message = "Hay un test térmico en curso; detenlo antes de calibrar la curva.";
                return false;
            }
            if (_hotkeyOverride)
            {
                message = "Cancela el máximo temporal de Fn+F1 antes de calibrar la curva.";
                return false;
            }
            if (_guardActive)
            {
                message = "El guardián térmico está activo; espera a que se libere antes de calibrar.";
                return false;
            }
            if (!_firmware.IsAvailable)
            {
                message = "WMI no disponible; no se puede calibrar la curva.";
                return false;
            }
            if (_lastFrame?.MaxTemp is not double temperature)
            {
                message = "Todavía no hay temperatura fiable de CPU/GPU; espera a que llegue una lectura.";
                return false;
            }

            var normalized = CurveCalibrationRunner.Normalize(options);
            var target = normalized.TargetTemperatureC;
            if (target is < 70 or > 85)
            {
                message = "El objetivo de calibración debe estar entre 70 y 85 °C.";
                return false;
            }
            if (_settings.GuardEnabled && target + 3.0 > _settings.GuardThreshold)
            {
                message = $"El objetivo ({target:0} °C) debe quedar al menos 3 °C por debajo del umbral del " +
                          $"guardián ({_settings.GuardThreshold} °C).";
                return false;
            }

            var abort = Math.Min(95.0, Math.Max(target + 8.0, 90.0));
            if (_settings.GuardEnabled) abort = Math.Min(abort, _settings.GuardThreshold - 1.0);
            if (abort <= target + normalized.ToleranceC)
            {
                message = "No hay margen térmico suficiente entre el objetivo y el límite de seguridad.";
                return false;
            }
            normalized.HardAbortTemperatureC = abort;

            var curveFan = FanMath.Interpolate(_settings.Curve, temperature);
            var initialFan = Math.Clamp(Math.Max(curveFan, 50), FanMath.MinPercent, FanMath.MaxPercent);
            if (temperature >= target - 2.0) initialFan = FanMath.MaxPercent;
            initialFan = FanMath.ClampPercent(initialFan);
            var plan = ExecutePlan(FanMath.BuildPlan(FanMode.Fixed, initialFan));
            if (!plan.Ok)
            {
                message = "No se pudo preparar el ventilador para la calibración: " +
                          DescribeErrors(plan.EssentialErrors);
                AddLog(LogLevel.Error, message);
                return false;
            }
            WarnOptional(plan);

            _calibrationPreviousMode = _mode;
            _calibrationFanPercent = initialFan;
            _commandedPercent = initialFan;
            _curveCurrentPercent = null;
            _curveFallback = false;
            _guardActive = false;
            _hotCount = 0;
            _coolCount = 0;
            _guardLostCount = 0;
            _curveDownCount = 0;
            _curveLostCount = 0;
            _curveCalibrationActive = true;
            if (target is 70 or 75 or 80 or 85) _settings.CurveCalibrationTargetC = (int)Math.Round(target);
            if (normalized.SecondsPerStage is 20 or 30 or 45 or 60)
                _settings.CurveCalibrationStageSeconds = normalized.SecondsPerStage;

            update = _curveCalibration.Start(
                normalized,
                _lastFrame?.CpuTemp,
                _lastFrame?.GpuTemp,
                initialFan,
                _now(),
                _settings.Curve);
            _lastMessage =
                $"Calibración de curva iniciada: objetivo {target:0} °C, fases " +
                $"{string.Join("/", normalized.LoadSteps)} % de CPU y {normalized.SecondsPerStage} s por fase. " +
                "Temperatura de control: la mayor entre CPU y GPU.";
            AddLog(LogLevel.Info, _lastMessage);
            _state = BuildState();
            state = _state;
            ok = true;
            message = _lastMessage;
        }
        if (ok)
        {
            StateChanged?.Invoke(state);
            if (update is not null) CurveCalibrationUpdated?.Invoke(update);
        }
        return ok;
    }

    /// <summary>Cancela la calibración y restaura el perfil que estaba activo.</summary>
    public void StopCurveCalibration()
    {
        CurveCalibrationStatus? update;
        ThermalState state;
        lock (_gate)
        {
            if (!_curveCalibrationActive && !_curveCalibration.IsActive) return;
            update = _curveCalibration.Cancel(_now());
            _curveCalibrationActive = false;
            RestorePreviousModeAfterCurveCalibrationLocked();
            _state = BuildState();
            state = _state;
        }
        StateChanged?.Invoke(state);
        if (update is not null) CurveCalibrationUpdated?.Invoke(update);
    }

    private CurveCalibrationStatus ProcessCurveCalibrationLocked(DateTime now, SensorFrame frame)
    {
        var status = _curveCalibration.AddSample(now, frame.CpuTemp, frame.GpuTemp);
        if (status.IsActive)
        {
            if (status.FanPercent != _calibrationFanPercent)
            {
                var plan = ExecutePlan(FanMath.BuildPlan(FanMode.Fixed, status.FanPercent));
                if (plan.Ok)
                {
                    WarnOptional(plan);
                    _calibrationFanPercent = status.FanPercent;
                    _commandedPercent = _calibrationFanPercent;
                }
                else
                {
                    status = _curveCalibration.Fail(
                        now,
                        "No se pudo aplicar la velocidad del ventilador: " +
                        DescribeErrors(plan.EssentialErrors));
                    _curveCalibrationActive = false;
                    ApplyNormalFallback("Calibración detenida; perfil Normal restaurado");
                    _state = BuildState();
                    return status;
                }
            }
            _state = BuildState();
            return status;
        }

        _curveCalibrationActive = false;
        if (status.Phase == CurveCalibrationPhase.Completed && status.Result is { } result)
        {
            if (!ApplyCalibratedCurveLocked(result))
                ApplyNormalFallback("No se pudo aplicar la curva calibrada; perfil Normal restaurado");
        }
        else
        {
            ApplyNormalFallback("Calibración detenida; perfil Normal restaurado");
        }
        _state = BuildState();
        return status;
    }

    private bool ApplyCalibratedCurveLocked(CurveCalibrationResult result)
    {
        var curve = FanMath.SanitizeCurve(result.FinalCurve);
        if (curve.Count < FanMath.MinCurvePoints || _lastFrame?.MaxTemp is not double temperature)
            return false;

        var target = FanMath.Interpolate(curve, temperature);
        var plan = ExecutePlan(FanMath.BuildPlan(FanMode.Curve, target));
        if (!plan.Ok)
        {
            _lastMessage = "No se pudo aplicar la curva calibrada: " + DescribeErrors(plan.EssentialErrors);
            AddLog(LogLevel.Error, _lastMessage);
            return false;
        }
        WarnOptional(plan);
        _settings.Curve = curve;
        _mode = FanMode.Curve;
        _guardActive = false;
        _curveFallback = false;
        _hotkeyOverride = false;
        _hotkeyPreviousMode = null;
        _temporaryMaxUntil = null;
        _hotCount = 0;
        _coolCount = 0;
        _guardLostCount = 0;
        _curveDownCount = 0;
        _curveLostCount = 0;
        _curveCurrentPercent = target;
        _commandedPercent = target;
        _lastMessage =
            $"Calibración completada: curva de {curve.Count} puntos aplicada " +
            $"(objetivo {result.Options.TargetTemperatureC:0} °C).";
        AddLog(LogLevel.Success, _lastMessage);
        return true;
    }

    private void RestorePreviousModeAfterCurveCalibrationLocked()
    {
        var previous = _calibrationPreviousMode;
        int? target = previous switch
        {
            FanMode.Fixed => FanMath.ClampPercent(_settings.FixedPercent),
            FanMode.CappedAuto => FanMath.ClampPercent(_settings.CappedAutoPercent),
            FanMode.Curve when _lastFrame?.MaxTemp is double temperature =>
                FanMath.Interpolate(_settings.Curve, temperature),
            _ => null
        };

        if (previous == FanMode.Curve && target is null)
        {
            ApplyNormalFallback(
                "Calibración cancelada sin temperatura fiable para la curva; perfil Normal restaurado");
            return;
        }

        var plan = ExecutePlan(FanMath.BuildPlan(previous, target ?? _settings.FixedPercent));
        if (!plan.Ok)
        {
            _lastMessage =
                $"No se pudo restaurar {FanModes.Label(previous)} tras la calibración: " +
                DescribeErrors(plan.EssentialErrors);
            AddLog(LogLevel.Error, _lastMessage);
            ApplyNormalFallback("Calibración cancelada; perfil Normal restaurado por seguridad");
            return;
        }
        WarnOptional(plan);
        _mode = previous;
        _guardActive = false;
        _curveFallback = false;
        _hotkeyOverride = false;
        _hotkeyPreviousMode = null;
        _temporaryMaxUntil = null;
        _hotCount = 0;
        _coolCount = 0;
        _guardLostCount = 0;
        _curveDownCount = 0;
        _curveLostCount = 0;
        _curveCurrentPercent = previous == FanMode.Curve ? target : null;
        _commandedPercent = previous switch
        {
            FanMode.Fixed or FanMode.CappedAuto or FanMode.Curve => target,
            FanMode.Turbo => 100,
            _ => null
        };
        _lastMessage = $"Calibración cancelada; perfil {FanModes.Label(previous)} restaurado.";
        AddLog(LogLevel.Warning, _lastMessage);
    }

    /// <summary>Restores the firmware curve to Normal; used by the emergency button.</summary>
    public bool RestoreNormal() => RequestMode(FanMode.Normal);

    private PlanResult ExecutePlan(List<FirmwareCall> calls)
    {
        var essential = new List<string>();
        var optional = new List<string>();
        foreach (var call in calls)
        {
            FirmwareResult result;
            try
            {
                result = _firmware.Invoke(call.Method, call.Args);
            }
            catch (Exception ex)
            {
                result = FirmwareResult.Fail(ex.Message);
            }

            if (!result.Ok)
            {
                var item = $"{call.Method}: {result.Error ?? "error desconocido"}";
                if (call.Optional)
                {
                    optional.Add(item);
                    continue;
                }
                essential.Add(item);
                break;
            }
            if (PlanDelayMs > 0) Thread.Sleep(PlanDelayMs);
        }
        return new PlanResult { Ok = essential.Count == 0, EssentialErrors = essential, OptionalErrors = optional };
    }

    private void WarnOptional(PlanResult result)
    {
        foreach (var failure in result.OptionalErrors)
        {
            var method = failure.Split(':', 2)[0];
            if (_warnedOptional.Add(method))
                AddLog(LogLevel.Warning, $"Método opcional no disponible ({failure}); se ignora.");
        }
    }

    private int? EffectivePercent()
    {
        if (_guardActive) return 100;
        if (_hotkeyOverride) return 100;
        if (_curveCalibrationActive) return _calibrationFanPercent;
        return _commandedPercent;
    }

    private ThermalState BuildState() => new()
    {
        Mode = _mode,
        GuardActive = _guardActive,
        CurveFallback = _curveFallback,
        HotkeyOverride = _hotkeyOverride,
        TemporaryMaxUntil = _temporaryMaxUntil,
        ThermalTestActive = _thermalTestActive,
        CurveCalibrationActive = _curveCalibrationActive,
        PowerLine = _currentPower,
        ActiveGameRuleExecutable = _activeGameRuleExe,
        AutoProfilesEnabled = _settings.AutoProfilesEnabled,
        CommandedPercent = _commandedPercent,
        FirmwareAvailable = _firmware.IsAvailable,
        FirmwareStatus = _firmware.StatusDetail,
        LastMessage = _lastMessage,
        GuardThreshold = _settings.GuardThreshold,
        GuardEnabled = _settings.GuardEnabled,
        UpdatedAt = _lastFrame is null ? DateTime.Now : _snapshot?.Timestamp ?? DateTime.Now
    };

    private static string Signature(ThermalState state) =>
        $"{state.Mode}|{state.GuardActive}|{state.CurveFallback}|{state.HotkeyOverride}|{(state.TemporaryMaxUntil is null ? "" : "timer")}|{state.ThermalTestActive}|{state.CurveCalibrationActive}|{state.PowerLine}|{state.ActiveGameRuleExecutable}|{state.AutoProfilesEnabled}|{state.CommandedPercent}|{state.FirmwareAvailable}|{state.GuardThreshold}|{state.GuardEnabled}|{state.LastMessage}";

    private static string DescribeErrors(IEnumerable<string> errors) =>
        string.Join("; ", errors.Take(3));

    private void AddLog(LogLevel level, string message)
    {
        var entry = new LogEntry { Timestamp = DateTime.Now, Level = level, Message = message };
        lock (_gate)
        {
            _logs.Add(entry);
            if (_logs.Count > MaxLogEntries) _logs.RemoveAt(0);
        }
        LogAdded?.Invoke(entry);
    }

    /// <summary>
    /// Stops the polling worker. By default it restores Normal unless the user
    /// explicitly disabled that safety setting.
    /// </summary>
    public void Shutdown()
    {
        lock (_gate)
        {
            if (_shutdown) return;
            _shutdown = true;
        }

        // A partir de aquí el bucle y nuevos comandos dejan de aceptar trabajo.
        _cts.Cancel();
        try
        {
            _loopTask?.Wait(1500);
        }
        catch
        {
        }

        lock (_gate)
        {
            if (_started)
            {
                var calibrationAtClose = _curveCalibrationActive;
                // Fn+F1 es siempre temporal: si estuviera activo al cerrar, se
                // restaura Normal aunque el usuario haya desactivado la opción
                // general de restauración al salir.
                if (_settings.RestoreNormalOnExit || _hotkeyOverride || calibrationAtClose)
                {
                    var result = ExecutePlan(FanMath.BuildPlan(FanMode.Normal));
                    if (result.Ok)
                    {
                        if (_hotkeyOverride)
                            AddLog(LogLevel.Warning, "Cierre con Fn+F1 activo: máximo temporal cancelado y perfil Normal restaurado.");
                        else if (calibrationAtClose)
                            AddLog(LogLevel.Warning, "Cierre con calibración de curva activa: benchmark detenido y perfil Normal restaurado.");
                        else
                            AddLog(LogLevel.Success, "Cierre: perfil Normal restaurado en el firmware.");
                    }
                    else
                        AddLog(LogLevel.Error, "Cierre: no se pudo restaurar Normal: " + DescribeErrors(result.EssentialErrors));
                }
                else
                {
                    AddLog(LogLevel.Warning, "Cierre sin restaurar Normal (opción desactivada por el usuario).");
                }
                if (calibrationAtClose)
                {
                    _curveCalibration.Cancel(DateTime.Now);
                    _curveCalibrationActive = false;
                }
            }
        }

        try { _sensors.Dispose(); } catch { }
        try { _firmware.Dispose(); } catch { }
        _cts.Dispose();
    }

    public void Dispose() => Shutdown();
}
