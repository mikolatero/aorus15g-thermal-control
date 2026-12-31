using System.Globalization;
using System.Text;
using Aorus15GThermal.Core;

namespace Aorus15GThermal;

public sealed class ThermalLogStats
{
    public bool Enabled { get; init; }
    public long SampleCount { get; init; }
    public string? CurrentPath { get; init; }
    public string? LastError { get; init; }
    public DateTime? SessionStartedAt { get; init; }
    public DateTime? LastWriteAt { get; init; }
    public double? PeakCpuC { get; init; }
    public double? PeakGpuC { get; init; }
    public double? PeakRpm { get; init; }
    public double? AverageCpuC { get; init; }
    public double? AverageGpuC { get; init; }
}

/// <summary>
/// Registro térmico continuo en CSV diario. Escribe una fila por lectura del
/// controlador (cada 2 s) mientras esté activado. No envía datos a ningún
/// sitio; el archivo se queda en la carpeta de registros de la aplicación.
/// </summary>
public sealed class ThermalSessionLogger : IDisposable
{
    private readonly object _sync = new();
    private readonly string _directory;
    private readonly Func<DateTime> _now;
    private bool _enabled;
    private StreamWriter? _writer;
    private string? _currentPath;
    private string? _lastError;
    private DateTime? _sessionStartedAt;
    private DateTime? _lastWriteAt;
    private long _sampleCount;
    private long _cpuSamples;
    private long _gpuSamples;
    private double _cpuSum;
    private double _gpuSum;
    private double? _peakCpu;
    private double? _peakGpu;
    private double? _peakRpm;

    public ThermalSessionLogger(string directory, Func<DateTime>? clock = null)
    {
        _directory = directory;
        _now = clock ?? (() => DateTime.Now);
    }

    public string DirectoryPath => _directory;

    public bool Enabled
    {
        get
        {
            lock (_sync) return _enabled;
        }
        set
        {
            lock (_sync)
            {
                if (_enabled == value) return;
                _enabled = value;
                if (value) ResetSessionLocked();
                else CloseWriterLocked();
            }
        }
    }

    public void Append(SensorSnapshot snapshot, ThermalState state)
    {
        lock (_sync)
        {
            if (!_enabled) return;
            try
            {
                var stamp = snapshot.Timestamp;
                var path = Path.Combine(_directory, $"thermal-{stamp:yyyyMMdd}.csv");
                if (_writer is null || !string.Equals(_currentPath, path, StringComparison.OrdinalIgnoreCase))
                    OpenWriterLocked(path);
                _writer!.WriteLine(ThermalLogCsv.BuildRow(stamp, snapshot.Frame, state));
                _writer.Flush();
                _lastWriteAt = stamp;
                _lastError = null;
                _sampleCount++;
                var frame = snapshot.Frame;
                if (frame.CpuTemp is double cpu)
                {
                    _cpuSum += cpu;
                    _cpuSamples++;
                    _peakCpu = _peakCpu is double peak ? Math.Max(peak, cpu) : cpu;
                }
                if (frame.GpuTemp is double gpu)
                {
                    _gpuSum += gpu;
                    _gpuSamples++;
                    _peakGpu = _peakGpu is double peak ? Math.Max(peak, gpu) : gpu;
                }
                foreach (var rpm in new[] { frame.Fan1Rpm, frame.Fan2Rpm })
                    if (rpm is double value)
                        _peakRpm = _peakRpm is double peak ? Math.Max(peak, value) : value;
            }
            catch (Exception ex)
            {
                _lastError = ex.Message;
                CloseWriterLocked();
            }
        }
    }

    public ThermalLogStats GetStats()
    {
        lock (_sync)
        {
            return new ThermalLogStats
            {
                Enabled = _enabled,
                SampleCount = _sampleCount,
                CurrentPath = _currentPath,
                LastError = _lastError,
                SessionStartedAt = _sessionStartedAt,
                LastWriteAt = _lastWriteAt,
                PeakCpuC = _peakCpu,
                PeakGpuC = _peakGpu,
                PeakRpm = _peakRpm,
                AverageCpuC = _cpuSamples > 0 ? Math.Round(_cpuSum / _cpuSamples, 1) : null,
                AverageGpuC = _gpuSamples > 0 ? Math.Round(_gpuSum / _gpuSamples, 1) : null
            };
        }
    }

    public bool ExportCurrent(string targetPath, out string error)
    {
        lock (_sync)
        {
            error = string.Empty;
            var source = _currentPath;
            if (string.IsNullOrWhiteSpace(source) || !File.Exists(source))
                source = Path.Combine(_directory, $"thermal-{_now():yyyyMMdd}.csv");
            if (!File.Exists(source))
            {
                error = "Todavía no hay ningún registro térmico guardado.";
                return false;
            }
            try
            {
                if (string.Equals(Path.GetFullPath(source), Path.GetFullPath(targetPath),
                        StringComparison.OrdinalIgnoreCase))
                    return true;
                using var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var output = new FileStream(targetPath, FileMode.Create, FileAccess.Write, FileShare.None);
                input.CopyTo(output);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }
    }

    public void Close()
    {
        lock (_sync)
        {
            _enabled = false;
            CloseWriterLocked();
        }
    }

    private void ResetSessionLocked()
    {
        _sampleCount = 0;
        _cpuSamples = 0;
        _gpuSamples = 0;
        _cpuSum = 0;
        _gpuSum = 0;
        _peakCpu = null;
        _peakGpu = null;
        _peakRpm = null;
        _sessionStartedAt = _now();
        _lastWriteAt = null;
        _lastError = null;
    }

    private void OpenWriterLocked(string path)
    {
        CloseWriterLocked();
        Directory.CreateDirectory(_directory);
        var isNew = !File.Exists(path) || new FileInfo(path).Length == 0;
        var stream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
        _writer = new StreamWriter(stream, new UTF8Encoding(isNew));
        _currentPath = path;
        if (isNew)
        {
            _writer.WriteLine(ThermalLogCsv.Header);
            _writer.Flush();
        }
    }

    private void CloseWriterLocked()
    {
        if (_writer is null) return;
        try { _writer.Flush(); } catch { }
        try { _writer.Dispose(); } catch { }
        _writer = null;
    }

    public void Dispose()
    {
        lock (_sync)
        {
            _enabled = false;
            CloseWriterLocked();
        }
    }
}
