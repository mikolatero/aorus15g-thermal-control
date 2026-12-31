using System.Diagnostics;
using System.Runtime.InteropServices;
using Aorus15GThermal.Core;

namespace Aorus15GThermal;

/// <summary>Proveedor real: proceso en primer plano y estado de alimentación.</summary>
public sealed class WindowsSystemStatusProvider : ISystemStatusProvider
{
    [StructLayout(LayoutKind.Sequential)]
    private struct SystemPowerStatus
    {
        public byte AcLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public int BatteryLifeTime;
        public int BatteryFullLifeTime;
    }

    [DllImport("kernel32.dll")]
    private static extern bool GetSystemPowerStatus(out SystemPowerStatus status);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    public bool? IsOnAcPower()
    {
        if (!GetSystemPowerStatus(out var status)) return null;
        return status.AcLineStatus switch
        {
            1 => true,
            0 => false,
            _ => null
        };
    }

    public string? GetForegroundExecutableName()
    {
        try
        {
            var handle = GetForegroundWindow();
            if (handle == IntPtr.Zero) return null;
            GetWindowThreadProcessId(handle, out var processId);
            if (processId == 0) return null;
            using var process = Process.GetProcessById((int)processId);
            return process.ProcessName + ".exe";
        }
        catch
        {
            return null;
        }
    }
}

/// <summary>Proveedor del modo demo: permite simular corriente y juego en pruebas.</summary>
public sealed class SimulationSystemStatusProvider : ISystemStatusProvider
{
    public bool OnAc { get; set; } = true;
    public string? Foreground { get; set; } = "explorer.exe";
    public string? GetForegroundExecutableName() => Foreground;
    public bool? IsOnAcPower() => OnAc;
}
