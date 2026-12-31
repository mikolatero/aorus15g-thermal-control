using System.Management;
using Aorus15GThermal.Core;
using LibreHardwareMonitor.Hardware;

namespace Aorus15GThermal;

/// <summary>
/// Combina los sensores del firmware Gigabyte (WMI) con LibreHardwareMonitor
/// como respaldo local. LibreHardwareMonitor solo se inicializa si falta alguna
/// temperatura o ambos RPM; no se usa para enviar órdenes a los ventiladores.
/// </summary>
public sealed class WindowsSensorFeed : ISensorFeed
{
    private readonly object _sync = new();
    private readonly WindowsMetrics _metrics = new();
    private readonly FileLog? _log;
    private readonly NvidiaTempReader _nvidia = new();
    private Computer? _computer;
    private bool _lhmAttempted;
    private bool _lhmAvailable;
    private DateTime _nextLhmAttempt = DateTime.MinValue;
    private DateTime _nextAcpiAttempt = DateTime.MinValue;
    private bool _disposed;
    private string _cpuName = string.Empty;
    private string _gpuName = string.Empty;

    public string SourceDescription { get; private set; } = "—";
    public string LhmStatus { get; private set; } = "no inicializado";
    public string AcpiStatus { get; private set; } = "no consultado";
    public string NvidiaStatus => _nvidia.Status;
    public string CpuName => _cpuName;

    public WindowsSensorFeed(FileLog? log = null)
    {
        _log = log;
        try
        {
            _cpuName = Microsoft.Win32.Registry.LocalMachine
                .OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0")
                ?.GetValue("ProcessorNameString")?.ToString()?.Trim() ?? string.Empty;
        }
        catch
        {
            _cpuName = string.Empty;
        }
    }

    public SensorFrame Read(FirmwareReadings firmwareReadings)
    {
        lock (_sync)
        {
            var frame = new SensorFrame();
            var sources = new List<string>();
            var usedWmi = false;
            if (firmwareReadings.CpuTemp is double cpuSource)
            {
                frame.CpuTemp = cpuSource;
                usedWmi = true;
            }
            if (firmwareReadings.GpuTemp is double gpuSource)
            {
                frame.GpuTemp = gpuSource;
                usedWmi = true;
            }
            if (firmwareReadings.Fan1Rpm is double fan1Source)
            {
                frame.Fan1Rpm = fan1Source;
                usedWmi = true;
            }
            if (firmwareReadings.Fan2Rpm is double fan2Source)
            {
                frame.Fan2Rpm = fan2Source;
                usedWmi = true;
            }
            if (usedWmi) sources.Add("WMI Gigabyte");

            if (frame.GpuTemp is null && _nvidia.TryReadTemperature(out var nvidiaTemp))
            {
                frame.GpuTemp = Math.Round(nvidiaTemp, 1);
                sources.Add("NVIDIA NVAPI");
                if (!string.IsNullOrWhiteSpace(_nvidia.GpuName))
                {
                    _gpuName = _nvidia.GpuName;
                    frame.GpuName = _gpuName;
                }
            }

            var needsLhm = frame.CpuTemp is null || frame.GpuTemp is null ||
                           (frame.Fan1Rpm is null && frame.Fan2Rpm is null);
            if (needsLhm && TryReadLhm(ref frame, out var lhmCpu, out var lhmGpu, out var lhmFans))
            {
                var usedLhm = false;
                if (frame.CpuTemp is null && lhmCpu is double cpu)
                {
                    frame.CpuTemp = cpu;
                    usedLhm = true;
                }
                if (frame.GpuTemp is null && lhmGpu is double gpu)
                {
                    frame.GpuTemp = gpu;
                    usedLhm = true;
                }
                if (frame.Fan1Rpm is null && frame.Fan2Rpm is null)
                {
                    var cpuFan = lhmFans.FirstOrDefault(f => f.Name.Contains("cpu", StringComparison.OrdinalIgnoreCase));
                    var gpuFan = lhmFans.FirstOrDefault(f => f.Name.Contains("gpu", StringComparison.OrdinalIgnoreCase));
                    if (string.IsNullOrEmpty(cpuFan.Name)) cpuFan = lhmFans.FirstOrDefault();
                    if (string.IsNullOrEmpty(gpuFan.Name) || gpuFan.Name == cpuFan.Name)
                        gpuFan = lhmFans.FirstOrDefault(f => f.Name != cpuFan.Name);
                    if (!string.IsNullOrEmpty(cpuFan.Name) && cpuFan.Value > 0)
                    {
                        frame.Fan1Rpm = cpuFan.Value;
                        frame.Fan1Name = string.IsNullOrWhiteSpace(cpuFan.Name) ? "Ventilador 1" : cpuFan.Name;
                        usedLhm = true;
                    }
                    if (!string.IsNullOrEmpty(gpuFan.Name) && gpuFan.Value > 0 && gpuFan.Name != cpuFan.Name)
                    {
                        frame.Fan2Rpm = gpuFan.Value;
                        frame.Fan2Name = string.IsNullOrWhiteSpace(gpuFan.Name) ? "Ventilador 2" : gpuFan.Name;
                        usedLhm = true;
                    }
                }
                if (usedLhm) sources.Add("LibreHardwareMonitor");
            }

            if (frame.CpuTemp is null && TryReadAcpiTemperature(out var acpiTemp))
            {
                frame.CpuTemp = acpiTemp;
                sources.Add("ACPI térmico");
            }

            frame.CpuLoad = _metrics.SampleCpuUsage();
            var memory = _metrics.SampleMemory();
            frame.RamUsedGb = memory.UsedGb;
            frame.RamTotalGb = memory.TotalGb;
            frame.CpuFrequencyMhz = _metrics.BaseFrequencyMhz;
            var frequency = _metrics.SampleCpuFrequency();
            frame.CpuCurrentMhz = frequency.CurrentMhz;
            frame.CpuMaxMhz = frequency.MaxMhz;
            if (!string.IsNullOrWhiteSpace(_gpuName)) frame.GpuName = _gpuName;
            frame.Source = sources.Count > 0 ? string.Join(" + ", sources) : "Sin sensores";
            SourceDescription = frame.Source;
            return frame;
        }
    }

    private bool TryReadLhm(
        ref SensorFrame frame,
        out double? cpuTemp,
        out double? gpuTemp,
        out List<(string Name, double Value)> fans)
    {
        cpuTemp = null;
        gpuTemp = null;
        fans = new List<(string Name, double Value)>();

        var now = DateTime.UtcNow;
        if ((!_lhmAttempted || !_lhmAvailable) && now >= _nextLhmAttempt)
        {
            _lhmAttempted = true;
            _nextLhmAttempt = now.AddSeconds(60);
            try
            {
                _computer?.Close();
                _computer = new Computer
                {
                    IsCpuEnabled = true,
                    IsGpuEnabled = true,
                    IsMotherboardEnabled = false,
                    IsControllerEnabled = false,
                    IsMemoryEnabled = false,
                    IsNetworkEnabled = false,
                    IsStorageEnabled = false,
                    IsPsuEnabled = false,
                    IsBatteryEnabled = false
                };
                _computer.Open();
                _lhmAvailable = true;
                LhmStatus = "activo como respaldo";
                _log?.Write("INFO", "LibreHardwareMonitor inicializado como respaldo de sensores.");
            }
            catch (Exception ex)
            {
                _lhmAvailable = false;
                LhmStatus = "no disponible: " + ex.Message;
                _log?.Write("WARN", "LibreHardwareMonitor no pudo inicializarse: " + ex.Message);
                try { _computer?.Close(); } catch { }
                _computer = null;
            }
        }

        if (!_lhmAvailable || _computer is null) return false;
        try
        {
            var cpuValues = new List<(string Name, double Value)>();
            var gpuValues = new List<(string Name, double Value)>();
            foreach (var hardware in _computer.Hardware)
                VisitHardware(hardware, cpuValues, gpuValues, fans, ref frame);

            if (cpuValues.Count > 0)
            {
                var package = cpuValues.Where(v => v.Name.Contains("package", StringComparison.OrdinalIgnoreCase)).ToList();
                cpuTemp = package.Count > 0 ? package.Max(v => v.Value) : cpuValues.Max(v => v.Value);
            }
            if (gpuValues.Count > 0)
            {
                var core = gpuValues.FirstOrDefault(v => v.Name.Equals("GPU Core", StringComparison.OrdinalIgnoreCase));
                gpuTemp = core.Name is not null ? core.Value : gpuValues.Max(v => v.Value);
            }
            return true;
        }
        catch (Exception ex)
        {
            LhmStatus = "error de lectura: " + ex.Message;
            _log?.Write("WARN", "LibreHardwareMonitor falló al leer sensores: " + ex.Message);
            return false;
        }
    }

    private void VisitHardware(
        IHardware hardware,
        List<(string Name, double Value)> cpuTemps,
        List<(string Name, double Value)> gpuTemps,
        List<(string Name, double Value)> fans,
        ref SensorFrame frame)
    {
        hardware.Update();
        var type = hardware.HardwareType;
        foreach (var sensor in hardware.Sensors)
        {
            if (sensor.Value is not float raw || float.IsNaN(raw) || float.IsInfinity(raw)) continue;
            var value = (double)raw;
            if (sensor.SensorType == SensorType.Temperature)
            {
                if (type == HardwareType.Cpu && value > 1 && value < 125)
                    cpuTemps.Add((sensor.Name, value));
                else if (type is HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel &&
                         value > 1 && value < 125)
                {
                    if (type == HardwareType.GpuNvidia)
                    {
                        // La GPU discreta tiene prioridad sobre la integrada.
                        gpuTemps.Insert(0, (sensor.Name, value));
                        _gpuName = hardware.Name;
                        frame.GpuName = hardware.Name;
                    }
                    else
                    {
                        gpuTemps.Add((sensor.Name, value));
                        if (string.IsNullOrWhiteSpace(_gpuName) && string.IsNullOrWhiteSpace(frame.GpuName))
                        {
                            _gpuName = hardware.Name;
                            frame.GpuName = hardware.Name;
                        }
                    }
                }
            }
            else if (sensor.SensorType == SensorType.Fan && value >= 0 && value <= 12000)
            {
                fans.Add((sensor.Name, value));
            }
        }

        foreach (var sub in hardware.SubHardware)
            VisitHardware(sub, cpuTemps, gpuTemps, fans, ref frame);
    }

    private bool TryReadAcpiTemperature(out double temperature)
    {
        temperature = 0;
        var now = DateTime.UtcNow;
        if (now < _nextAcpiAttempt) return false;
        _nextAcpiAttempt = now.AddSeconds(30);
        try
        {
            using var searcher = new ManagementObjectSearcher(
                @"root\WMI", "SELECT CurrentTemperature FROM MSAcpi_ThermalZoneTemperature");
            using var results = searcher.Get();
            var best = double.MinValue;
            foreach (ManagementObject item in results)
            {
                try
                {
                    var raw = Convert.ToDouble(item["CurrentTemperature"]);
                    var celsius = raw / 10.0 - 273.15;
                    if (celsius > 1 && celsius < 125) best = Math.Max(best, celsius);
                }
                finally
                {
                    item.Dispose();
                }
            }
            if (best > double.MinValue)
            {
                temperature = Math.Round(best, 1);
                AcpiStatus = $"activo ({temperature:0.0} °C)";
                return true;
            }
            AcpiStatus = "sin zonas térmicas válidas";
        }
        catch (Exception ex)
        {
            AcpiStatus = "no disponible: " + ex.Message;
        }
        return false;
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed) return;
            _disposed = true;
            try { _computer?.Close(); } catch { }
            _computer = null;
        }
    }
}
