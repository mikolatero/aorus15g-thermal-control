using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Aorus15GThermal;

/// <summary>Ligeras métricas nativas: uso de CPU, RAM y frecuencia base.</summary>
public sealed class WindowsMetrics
{
    private ulong _lastIdle;
    private ulong _lastKernel;
    private ulong _lastUser;
    private bool _hasCpuSample;
    private double? _baseFrequencyMhz;
    private bool _readFrequency;

    public double SampleCpuUsage()
    {
        if (!GetSystemTimes(out var idleTime, out var kernelTime, out var userTime)) return 0;
        var idle = ToUInt64(idleTime);
        var kernel = ToUInt64(kernelTime);
        var user = ToUInt64(userTime);
        if (!_hasCpuSample)
        {
            _lastIdle = idle;
            _lastKernel = kernel;
            _lastUser = user;
            _hasCpuSample = true;
            return 0;
        }

        var idleDelta = idle - _lastIdle;
        var totalDelta = (kernel - _lastKernel) + (user - _lastUser);
        _lastIdle = idle;
        _lastKernel = kernel;
        _lastUser = user;
        if (totalDelta == 0) return 0;
        var busy = totalDelta > idleDelta ? totalDelta - idleDelta : 0;
        return Math.Clamp(Math.Round(busy * 100.0 / totalDelta, 1), 0, 100);
    }

    public (double UsedGb, double TotalGb) SampleMemory()
    {
        var status = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        if (!GlobalMemoryStatusEx(ref status)) return (0, 0);
        var total = status.ullTotalPhys / 1024.0 / 1024.0 / 1024.0;
        var available = status.ullAvailPhys / 1024.0 / 1024.0 / 1024.0;
        return (Math.Max(0, total - available), total);
    }

    public double? BaseFrequencyMhz
    {
        get
        {
            if (_readFrequency) return _baseFrequencyMhz;
            _readFrequency = true;
            try
            {
                using var key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
                if (key?.GetValue("~MHz") is { } value)
                    _baseFrequencyMhz = Convert.ToDouble(value);
            }
            catch
            {
                _baseFrequencyMhz = null;
            }
            return _baseFrequencyMhz;
        }
    }

    /// <summary>
    /// Frecuencia actual y máxima notificada por Windows a través de
    /// CallNtPowerInformation (ProcessorInformation). No necesita driver.
    /// </summary>
    public (double? CurrentMhz, double? MaxMhz) SampleCpuFrequency()
    {
        try
        {
            var count = Environment.ProcessorCount;
            var itemSize = Marshal.SizeOf<PROCESSOR_POWER_INFORMATION>();
            var buffer = Marshal.AllocHGlobal(itemSize * count);
            try
            {
                var status = CallNtPowerInformation(11, IntPtr.Zero, 0, buffer, (uint)(itemSize * count));
                if (status != 0) return (null, null);
                double sum = 0;
                double max = 0;
                var valid = 0;
                for (var i = 0; i < count; i++)
                {
                    var info = Marshal.PtrToStructure<PROCESSOR_POWER_INFORMATION>(
                        IntPtr.Add(buffer, i * itemSize));
                    if (info.MaxMhz > 0) max = Math.Max(max, info.MaxMhz);
                    if (info.CurrentMhz > 0)
                    {
                        sum += info.CurrentMhz;
                        valid++;
                    }
                }
                return valid > 0 ? (Math.Round(sum / valid), max > 0 ? max : null) : (null, null);
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }
        catch
        {
            return (null, null);
        }
    }

    private static ulong ToUInt64(FILETIME time) => ((ulong)time.dwHighDateTime << 32) | time.dwLowDateTime;

    [StructLayout(LayoutKind.Sequential)]
    private struct FILETIME
    {
        public uint dwLowDateTime;
        public uint dwHighDateTime;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PROCESSOR_POWER_INFORMATION
    {
        public uint Number;
        public uint MaxMhz;
        public uint CurrentMhz;
        public uint MhzLimit;
        public uint MaxIdleState;
        public uint CurrentIdleState;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemTimes(out FILETIME idleTime, out FILETIME kernelTime, out FILETIME userTime);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

    [DllImport("powrprof.dll")]
    private static extern uint CallNtPowerInformation(
        int informationLevel,
        IntPtr inputBuffer,
        uint inputBufferLength,
        IntPtr outputBuffer,
        uint outputBufferLength);
}
