using Aorus15GThermal.Core;

namespace Aorus15GThermal;

/// <summary>Firmware y sensores simulados para probar la interfaz sin el portátil.</summary>
public sealed class SimulationState
{
    private readonly object _sync = new();
    private readonly DateTime _start = DateTime.Now;
    private readonly bool _hotSpikes;
    private bool _autoEnabled;
    private bool _fixedEnabled;
    private bool _stepEnabled;
    private bool _capMode;
    private double _fixedRaw = 137;
    private double _capRaw = 160;
    private int _nvTarget;
    private double _reportedCpuLoad = 5;
    private double _smoothedLoad = 5;
    private double _simCpuTemp = 62;
    private double _simGpuTemp = 55;

    public SimulationState(bool hotSpikes = false)
    {
        _hotSpikes = hotSpikes;
    }

    public double? CommandedPercent { get; private set; }

    /// <summary>Carga GPU simulada (0–100 %). Solo la usa el modo demo y las capturas.</summary>
    public double SimulatedGpuLoad { get; set; }

    public void ApplyCall(string method, IReadOnlyDictionary<string, object>? args)
    {
        lock (_sync)
        {
            var data = args is not null && args.TryGetValue("Data", out var raw)
                ? Convert.ToDouble(raw)
                : (double?)null;
            switch (method)
            {
                case "SetAutoFanStatus":
                    _autoEnabled = data is > 0;
                    if (_autoEnabled)
                    {
                        _fixedEnabled = false;
                        _stepEnabled = false;
                    }
                    break;
                case "SetFixedFanStatus":
                    _fixedEnabled = data is > 0;
                    if (_fixedEnabled) _capMode = false;
                    break;
                case "SetStepFanStatus":
                    _stepEnabled = data is > 0;
                    break;
                case "SetFixedFanSpeed":
                    if (data is > 0) _fixedRaw = data.Value;
                    break;
                case "SetFanAdjustStatus":
                    if (data is > 0)
                    {
                        _capRaw = data.Value;
                        _capMode = true;
                        _fixedEnabled = false;
                    }
                    break;
                case "SetGPUFanDuty":
                    break;
                case "SetNvThermalTarget":
                    _nvTarget = data is > 0 ? 1 : 0;
                    break;
            }

            if (_autoEnabled)
            {
                CommandedPercent = null;
            }
            else if (_stepEnabled && _fixedEnabled)
            {
                CommandedPercent = FanMath.ClampPercent(_fixedRaw / 229.0 * 100.0);
            }
            else if (_stepEnabled && _capMode && _capRaw > 0)
            {
                CommandedPercent = FanMath.ClampPercent(_capRaw / 229.0 * 100.0);
            }
            else
            {
                CommandedPercent = null;
            }
        }
    }

    /// <summary>La carga real de CPU se mide en SimulatedSensorFeed y se comunica aquí.</summary>
    public void ReportCpuLoad(double loadPercent)
    {
        _reportedCpuLoad = Math.Clamp(loadPercent, 0, 100);
    }

    public FirmwareReadings Read()
    {
        lock (_sync)
        {
            var elapsed = (DateTime.Now - _start).TotalSeconds;
            _smoothedLoad += (_reportedCpuLoad - _smoothedLoad) * 0.45;
            var fanPercent = CommandedPercent ??
                             (_autoEnabled ? 45.0 : _nvTarget == 1 ? 40.0 : 50.0);
            var eqCpu = 69.778 + 0.31508 * _smoothedLoad - 0.242857 * fanPercent;
            var eqGpu = 50.0 + 0.28 * Math.Clamp(SimulatedGpuLoad, 0, 100) - 0.12 * (fanPercent - 45.0);
            _simCpuTemp += (eqCpu - _simCpuTemp) * 0.35;
            _simGpuTemp += (eqGpu - _simGpuTemp) * 0.35;

            var cpu = _simCpuTemp + 0.6 * Math.Sin(elapsed / 5.3) + 0.3 * Math.Sin(elapsed / 1.7);
            var gpu = _simGpuTemp + 0.5 * Math.Sin(elapsed / 7.1 + 0.8);
            if (_hotSpikes)
            {
                var phase = elapsed % 46.0;
                if (phase is >= 27.0 and < 35.0)
                {
                    cpu += 31.0;
                    gpu += 16.0;
                }
            }

            cpu = Math.Clamp(cpu, 35, 99.5);
            gpu = Math.Clamp(gpu, 35, 97);

            double fan1;
            double fan2;
            if (CommandedPercent is double value)
            {
                fan1 = 1400 + 48 * value + 35 * Math.Sin(elapsed / 4.2);
                fan2 = 1330 + 46 * value + 30 * Math.Sin(elapsed / 5.1 + 1.2);
            }
            else if (_autoEnabled)
            {
                fan1 = 3150 + (cpu - 55) * 36;
                fan2 = 3000 + (gpu - 50) * 34;
            }
            else if (_nvTarget == 1)
            {
                fan1 = 1850 + (cpu - 50) * 24;
                fan2 = 1780 + (gpu - 45) * 22;
            }
            else
            {
                fan1 = 2450 + (cpu - 50) * 31;
                fan2 = 2350 + (gpu - 45) * 30;
            }

            var readings = new FirmwareReadings
            {
                CpuTemp = Math.Round(cpu, 1),
                GpuTemp = Math.Round(gpu, 1),
                Fan1Rpm = Math.Round(Math.Clamp(fan1, 0, 7000)),
                Fan2Rpm = Math.Round(Math.Clamp(fan2, 0, 7000))
            };
            readings.Raw["getCpuTemp"] = readings.CpuTemp.Value;
            readings.Raw["getGpuTemp1"] = readings.GpuTemp.Value;
            readings.Raw["getRpm1"] = readings.Fan1Rpm.Value;
            readings.Raw["getRpm2"] = readings.Fan2Rpm.Value;
            return readings;
        }
    }
}

public sealed class SimulatedFirmware : IFirmware
{
    private static readonly HashSet<string> KnownMethods = new(StringComparer.OrdinalIgnoreCase)
    {
        "SetAutoFanStatus", "SetFixedFanStatus", "SetStepFanStatus", "SetFixedFanSpeed",
        "SetGPUFanDuty", "SetFanAdjustStatus", "SetNvThermalTarget"
    };

    private readonly SimulationState _state;
    private bool _disposed;

    public bool IsSimulation => true;
    public bool IsAvailable => !_disposed;
    public string StatusDetail => "SIMULACIÓN · no se envía ninguna orden al hardware";

    public SimulatedFirmware(bool hotSpikes = false) : this(new SimulationState(hotSpikes))
    {
    }

    public SimulatedFirmware(SimulationState state)
    {
        _state = state;
    }

    public FirmwareReadings ReadSensors() => _state.Read();

    public FirmwareResult Invoke(string method, IReadOnlyDictionary<string, object>? args)
    {
        if (_disposed) return FirmwareResult.Fail("simulador cerrado");
        if (!KnownMethods.Contains(method)) return FirmwareResult.Fail("método no simulado");
        _state.ApplyCall(method, args);
        var values = new Dictionary<string, object?> { ["Data"] = 0 };
        return FirmwareResult.Success(values);
    }

    public void RefreshConnection()
    {
    }

    public void Dispose() => _disposed = true;
}

public sealed class SimulatedSensorFeed : ISensorFeed
{
    private readonly WindowsMetrics _metrics = new();
    private readonly SimulationState? _state;

    public SimulatedSensorFeed()
    {
    }

    public SimulatedSensorFeed(SimulationState state)
    {
        _state = state;
    }

    public string SourceDescription => "Simulación local";

    public SensorFrame Read(FirmwareReadings firmwareReadings)
    {
        var frame = new SensorFrame
        {
            CpuTemp = firmwareReadings.CpuTemp,
            GpuTemp = firmwareReadings.GpuTemp,
            Fan1Rpm = firmwareReadings.Fan1Rpm,
            Fan2Rpm = firmwareReadings.Fan2Rpm,
            CpuLoad = _metrics.SampleCpuUsage(),
            CpuFrequencyMhz = _metrics.BaseFrequencyMhz,
            Source = "Simulación local"
        };
        var frequency = _metrics.SampleCpuFrequency();
        frame.CpuCurrentMhz = frequency.CurrentMhz;
        frame.CpuMaxMhz = frequency.MaxMhz;
        var memory = _metrics.SampleMemory();
        frame.RamUsedGb = memory.UsedGb;
        frame.RamTotalGb = memory.TotalGb;
        _state?.ReportCpuLoad(frame.CpuLoad);
        return frame;
    }

    public void Dispose()
    {
    }
}
