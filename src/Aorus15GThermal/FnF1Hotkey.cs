using System.Runtime.InteropServices;

namespace Aorus15GThermal;

/// <summary>
/// Escucha el informe HID propietario que envía el teclado interno al pulsar
/// Fn+F1. ControlCenter lo recibe como raw input HID (usage page 0xFF02,
/// usage 1) y lo interpreta como un informe de 4 bytes: 04 00 00 84.
/// No es un hotkey de Windows ni una escritura directa al EC.
/// </summary>
public sealed class FnF1Hotkey
{
    public const ushort VendorUsagePage = 0xFF02;
    public const ushort VendorUsage = 0x01;
    private const uint RidEvInputSink = 0x00000100;
    private const uint RidEvRemove = 0x00000001;
    private const uint RidInput = 0x10000003;
    private const uint RimTypeHid = 2;

    [StructLayout(LayoutKind.Sequential)]
    private struct RawInputDevice
    {
        public ushort UsagePage;
        public ushort Usage;
        public uint Flags;
        public IntPtr Target;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RawInputHeader
    {
        public uint Type;
        public uint Size;
        public IntPtr Device;
        public IntPtr WParam;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterRawInputDevices(
        [In] RawInputDevice[] rawInputDevices,
        uint numDevices,
        uint size);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetRawInputData(
        IntPtr rawInputHandle,
        uint command,
        IntPtr data,
        ref uint dataSize,
        uint headerSize);

    public bool IsRegistered { get; private set; }
    public string Status { get; private set; } = "sin inicializar";

    public bool Register(IntPtr windowHandle)
    {
        try
        {
            var devices = new[]
            {
                new RawInputDevice
                {
                    UsagePage = VendorUsagePage,
                    Usage = VendorUsage,
                    Flags = RidEvInputSink,
                    Target = windowHandle
                }
            };
            var size = (uint)Marshal.SizeOf<RawInputDevice>();
            if (RegisterRawInputDevices(devices, 1, size))
            {
                IsRegistered = true;
                Status = "Fn+F1 activo (raw input HID propietario 0xFF02/1)";
                return true;
            }

            var error = Marshal.GetLastWin32Error();
            IsRegistered = false;
            Status = $"Fn+F1 no disponible (RegisterRawInputDevices: error {error})";
            return false;
        }
        catch (Exception ex)
        {
            IsRegistered = false;
            Status = "Fn+F1 no disponible: " + ex.Message;
            return false;
        }
    }

    public void Unregister()
    {
        if (!IsRegistered) return;
        try
        {
            var devices = new[]
            {
                new RawInputDevice
                {
                    UsagePage = VendorUsagePage,
                    Usage = VendorUsage,
                    Flags = RidEvRemove,
                    Target = IntPtr.Zero
                }
            };
            RegisterRawInputDevices(devices, 1, (uint)Marshal.SizeOf<RawInputDevice>());
        }
        catch
        {
        }
        IsRegistered = false;
        Status = "Fn+F1 detenido";
    }

    /// <summary>Procesa un WM_INPUT y devuelve true solo para el informe de Fn+F1.</summary>
    public bool MatchesRawInput(IntPtr rawInputHandle)
    {
        if (!IsRegistered || rawInputHandle == IntPtr.Zero) return false;
        var headerSize = (uint)Marshal.SizeOf<RawInputHeader>();
        var size = 0u;
        GetRawInputData(rawInputHandle, RidInput, IntPtr.Zero, ref size, headerSize);
        if (size < headerSize + 8) return false;

        var buffer = Marshal.AllocHGlobal((int)size);
        try
        {
            var copied = GetRawInputData(rawInputHandle, RidInput, buffer, ref size, headerSize);
            if (copied == uint.MaxValue || size < headerSize + 8) return false;

            var header = Marshal.PtrToStructure<RawInputHeader>(buffer);
            var sizeHid = (uint)Marshal.ReadInt32(buffer, (int)headerSize);
            var count = (uint)Marshal.ReadInt32(buffer, (int)headerSize + 4);
            if (header.Type != RimTypeHid || sizeHid != 4 || count < 1) return false;
            if (size < headerSize + 8 + sizeHid) return false;

            var report = new byte[4];
            Marshal.Copy(IntPtr.Add(buffer, (int)(headerSize + 8)), report, 0, report.Length);
            return IsFnF1Report(header.Type, sizeHid, count, report);
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    /// <summary>
    /// El original comprueba dwType == RIM_TYPEHID (2), el primer ushort del
    /// informe (4) y los 4 bytes del informe (0x84000004 little-endian).
    /// </summary>
    public static bool IsFnF1Report(uint type, uint sizeHid, uint count, ReadOnlySpan<byte> rawData) =>
        type == RimTypeHid &&
        sizeHid == 4 &&
        count >= 1 &&
        rawData.Length >= 4 &&
        rawData[0] == 0x04 &&
        rawData[1] == 0x00 &&
        rawData[2] == 0x00 &&
        rawData[3] == 0x84;
}
