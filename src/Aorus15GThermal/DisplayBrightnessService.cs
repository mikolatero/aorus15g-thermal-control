using System.Management;
using System.Runtime.InteropServices;
using Aorus15GThermal.Core;

namespace Aorus15GThermal;

/// <summary>
/// Brillo del panel mediante WMI (WmiMonitorBrightnessMethods). Si el firmware
/// no expone esa clase, usa el ajuste de brillo del plan de energía activo,
/// que es la vía que empleaba el OSD original de GIGABYTE.
/// </summary>
public sealed class DisplayBrightnessService
{
    private readonly object _sync = new();
    private int _mode; // 0 = desconocido, 1 = WMI, 2 = plan de energía
    private string _source = "sin inicializar";

    public string SourceDescription
    {
        get { lock (_sync) return _source; }
    }

    public bool TryGetBrightness(out int percent)
    {
        lock (_sync)
        {
            if (_mode == 0)
            {
                if (TryGetWmi(out percent))
                {
                    _mode = 1;
                    _source = "WMI de pantalla";
                    return true;
                }
                if (TryGetPowerScheme(out percent))
                {
                    _mode = 2;
                    _source = "plan de energía de Windows";
                    return true;
                }
                percent = 0;
                _source = "no disponible";
                return false;
            }

            if (_mode == 1 && TryGetWmi(out percent)) return true;
            if (TryGetPowerScheme(out percent))
            {
                _mode = 2;
                _source = "plan de energía de Windows";
                return true;
            }
            percent = 0;
            _source = "no disponible";
            return false;
        }
    }

    public bool TrySetBrightness(int percent)
    {
        percent = QuickControlMath.ClampPercent(percent);
        lock (_sync)
        {
            if (_mode != 2 && TrySetWmi(percent))
            {
                _mode = 1;
                _source = "WMI de pantalla";
                return true;
            }
            if (TrySetPowerScheme(percent))
            {
                _mode = 2;
                _source = "plan de energía de Windows";
                return true;
            }
            _source = "no disponible";
            return false;
        }
    }

    private static ManagementScope CreateScope() => new(
        @"\\.\root\WMI",
        new ConnectionOptions
        {
            EnablePrivileges = true,
            Impersonation = ImpersonationLevel.Impersonate,
            Timeout = TimeSpan.FromSeconds(5)
        });

    private static bool TryGetWmi(out int percent)
    {
        percent = 0;
        try
        {
            var scope = CreateScope();
            scope.Connect();
            using var searcher = new ManagementObjectSearcher(
                scope, new ObjectQuery("SELECT CurrentBrightness FROM WmiMonitorBrightness"));
            using var results = searcher.Get();
            foreach (ManagementObject item in results)
            {
                using (item)
                {
                    if (item["CurrentBrightness"] is not IConvertible value) continue;
                    percent = QuickControlMath.ClampPercent(Convert.ToInt32(value));
                    return true;
                }
            }
        }
        catch
        {
        }
        return false;
    }

    private static bool TrySetWmi(int percent)
    {
        try
        {
            var scope = CreateScope();
            scope.Connect();
            using var searcher = new ManagementObjectSearcher(
                scope, new ObjectQuery("SELECT * FROM WmiMonitorBrightnessMethods"));
            using var results = searcher.Get();
            foreach (ManagementObject item in results)
            {
                using (item)
                using (var parameters = item.GetMethodParameters("WmiSetBrightness"))
                {
                    parameters["Timeout"] = (uint)0;
                    parameters["Brightness"] = (byte)percent;
                    item.InvokeMethod("WmiSetBrightness", parameters, null);
                    return true;
                }
            }
        }
        catch
        {
        }
        return false;
    }

    // Fallback usado por el OSD original: brillo del plan de energía activo.
    private static Guid VideoSubgroup =
        new("7516b95f-f776-4464-8c53-06167f40cc99");
    private static Guid VideoBrightness =
        new("aded5e82-b909-4619-9949-f5d71dac0bcb");

    [StructLayout(LayoutKind.Sequential)]
    private struct SystemPowerStatus
    {
        public byte AcLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public uint BatteryLifeTime;
        public uint BatteryFullLifeTime;
    }

    [DllImport("kernel32.dll")]
    private static extern bool GetSystemPowerStatus(out SystemPowerStatus status);

    [DllImport("powrprof.dll")]
    private static extern uint PowerGetActiveScheme(IntPtr userRootPowerKey, out IntPtr activePolicyGuid);

    [DllImport("powrprof.dll")]
    private static extern uint PowerReadACValueIndex(
        IntPtr rootPowerKey, ref Guid schemeGuid, ref Guid subGroupGuid,
        ref Guid powerSettingGuid, out uint valueIndex);

    [DllImport("powrprof.dll")]
    private static extern uint PowerReadDCValueIndex(
        IntPtr rootPowerKey, ref Guid schemeGuid, ref Guid subGroupGuid,
        ref Guid powerSettingGuid, out uint valueIndex);

    [DllImport("powrprof.dll")]
    private static extern uint PowerWriteACValueIndex(
        IntPtr rootPowerKey, ref Guid schemeGuid, ref Guid subGroupGuid,
        ref Guid powerSettingGuid, uint valueIndex);

    [DllImport("powrprof.dll")]
    private static extern uint PowerWriteDCValueIndex(
        IntPtr rootPowerKey, ref Guid schemeGuid, ref Guid subGroupGuid,
        ref Guid powerSettingGuid, uint valueIndex);

    [DllImport("powrprof.dll")]
    private static extern uint PowerSetActiveScheme(IntPtr userRootPowerKey, ref Guid schemeGuid);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr memory);

    private static bool TryReadActiveScheme(out Guid scheme)
    {
        scheme = Guid.Empty;
        if (PowerGetActiveScheme(IntPtr.Zero, out var pointer) != 0 ||
            pointer == IntPtr.Zero) return false;
        try
        {
            scheme = Marshal.PtrToStructure<Guid>(pointer);
            return true;
        }
        finally
        {
            LocalFree(pointer);
        }
    }

    private static bool IsOnAc()
    {
        return GetSystemPowerStatus(out var status) && status.AcLineStatus == 1;
    }

    private static bool TryGetPowerScheme(out int percent)
    {
        percent = 0;
        try
        {
            if (!TryReadActiveScheme(out var scheme)) return false;
            uint value;
            var result = IsOnAc()
                ? PowerReadACValueIndex(IntPtr.Zero, ref scheme, ref VideoSubgroup,
                    ref VideoBrightness, out value)
                : PowerReadDCValueIndex(IntPtr.Zero, ref scheme, ref VideoSubgroup,
                    ref VideoBrightness, out value);
            if (result != 0) return false;
            percent = QuickControlMath.ClampPercent((int)value);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static bool TrySetPowerScheme(int percent)
    {
        try
        {
            if (!TryReadActiveScheme(out var scheme)) return false;
            var value = (uint)QuickControlMath.ClampPercent(percent);
            var result = IsOnAc()
                ? PowerWriteACValueIndex(IntPtr.Zero, ref scheme, ref VideoSubgroup,
                    ref VideoBrightness, value)
                : PowerWriteDCValueIndex(IntPtr.Zero, ref scheme, ref VideoSubgroup,
                    ref VideoBrightness, value);
            if (result != 0) return false;
            return PowerSetActiveScheme(IntPtr.Zero, ref scheme) == 0;
        }
        catch
        {
            return false;
        }
    }
}
