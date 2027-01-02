using System.Runtime.InteropServices;
using Aorus15GThermal.Core;

namespace Aorus15GThermal;

public sealed record AudioVolumeState(int Percent, bool Muted);

/// <summary>
/// Volumen y silencio del endpoint de reproducción predeterminado mediante
/// Core Audio (IAudioEndpointVolume). Se implementa la interfaz COM directamente
/// para no redistribuir ninguna DLL de terceros.
/// </summary>
public sealed class AudioVolumeService : IDisposable
{
    private const uint ClsCtxAll = 23;
    private const int RenderEndpoint = 0;
    private const int ConsoleRole = 0;

    private readonly object _sync = new();
    private IMMDeviceEnumerator? _enumerator;
    private IMMDevice? _device;
    private IAudioEndpointVolume? _endpoint;
    private VolumeCallback? _callback;
    private bool _initialized;
    private bool _disposed;
    private string _error = string.Empty;

    public event Action<AudioVolumeState>? VolumeChanged;

    public bool IsAvailable
    {
        get { lock (_sync) return EnsureInitialized(); }
    }

    public string Error
    {
        get { lock (_sync) return _error; }
    }

    public bool TryGetState(out AudioVolumeState state)
    {
        lock (_sync)
        {
            state = new AudioVolumeState(0, false);
            if (!EnsureInitialized()) return false;
            try
            {
                var hr = _endpoint!.GetMasterVolumeLevelScalar(out var scalar);
                if (hr != 0) return false;
                hr = _endpoint.GetMute(out var muted);
                if (hr != 0) return false;
                state = new AudioVolumeState(QuickControlMath.PercentFromScalar(scalar), muted);
                return true;
            }
            catch (Exception ex)
            {
                _error = ex.Message;
                return false;
            }
        }
    }

    public bool TrySetPercent(int percent)
    {
        lock (_sync)
        {
            if (!EnsureInitialized()) return false;
            try
            {
                var context = Guid.Empty;
                var hr = _endpoint!.SetMasterVolumeLevelScalar(
                    QuickControlMath.ScalarFromPercent(percent), ref context);
                if (hr < 0)
                {
                    _error = "Core Audio devolvió 0x" + hr.ToString("X8") + ".";
                    return false;
                }
                return true;
            }
            catch (Exception ex)
            {
                _error = ex.Message;
                return false;
            }
        }
    }

    public bool TrySetMuted(bool muted)
    {
        lock (_sync)
        {
            if (!EnsureInitialized()) return false;
            try
            {
                var context = Guid.Empty;
                var hr = _endpoint!.SetMute(muted, ref context);
                if (hr < 0)
                {
                    _error = "Core Audio devolvió 0x" + hr.ToString("X8") + ".";
                    return false;
                }
                return true;
            }
            catch (Exception ex)
            {
                _error = ex.Message;
                return false;
            }
        }
    }

    private bool EnsureInitialized()
    {
        if (_initialized) return true;
        if (_disposed) return false;
        try
        {
            _enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
            var hr = _enumerator.GetDefaultAudioEndpoint(RenderEndpoint, ConsoleRole, out _device);
            if (hr != 0 || _device is null)
            {
                _error = "No hay un dispositivo de reproducción predeterminado (0x" +
                         hr.ToString("X8") + ").";
                return false;
            }

            var iid = typeof(IAudioEndpointVolume).GUID;
            hr = _device.Activate(ref iid, ClsCtxAll, IntPtr.Zero, out var endpoint);
            if (hr != 0 || endpoint is not IAudioEndpointVolume volume)
            {
                _error = "No se pudo activar Core Audio (0x" + hr.ToString("X8") + ").";
                return false;
            }
            _endpoint = volume;
            _callback = new VolumeCallback(this);
            hr = _endpoint.RegisterControlChangeNotify(_callback);
            if (hr != 0)
                _error = "Core Audio no aceptó las notificaciones de volumen (0x" +
                         hr.ToString("X8") + ").";
            _initialized = true;
            _error = string.Empty;
            return true;
        }
        catch (Exception ex)
        {
            _error = ex.Message;
            return false;
        }
    }

    private void HandleNotification(IntPtr data)
    {
        if (data == IntPtr.Zero || _disposed) return;
        try
        {
            var notification = Marshal.PtrToStructure<AudioVolumeNotificationData>(data);
            var state = new AudioVolumeState(
                QuickControlMath.PercentFromScalar(notification.MasterVolume),
                notification.Muted);
            VolumeChanged?.Invoke(state);
        }
        catch
        {
        }
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed) return;
            _disposed = true;
            if (_endpoint is not null && _callback is not null)
            {
                try { _endpoint.UnregisterControlChangeNotify(_callback); } catch { }
            }
            _callback = null;
            _endpoint = null;
            _device = null;
            _enumerator = null;
            _initialized = false;
        }
    }

    [ComVisible(true)]
    [ClassInterface(ClassInterfaceType.None)]
    private sealed class VolumeCallback : IAudioEndpointVolumeCallback
    {
        private readonly AudioVolumeService _owner;
        public VolumeCallback(AudioVolumeService owner) => _owner = owner;
        public void OnNotify(IntPtr notifyData) => _owner.HandleNotification(notifyData);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct AudioVolumeNotificationData
    {
        public Guid EventContext;
        [MarshalAs(UnmanagedType.Bool)]
        public bool Muted;
        public float MasterVolume;
        public uint Channels;
    }

    [ComImport]
    [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        [PreserveSig]
        int EnumAudioEndpoints(int dataFlow, int stateMask, out IntPtr devices);

        [PreserveSig]
        int GetDefaultAudioEndpoint(
            int dataFlow, int role, [MarshalAs(UnmanagedType.Interface)] out IMMDevice? device);
    }

    [ComImport]
    [Guid("D666063F-1587-4E43-81F1-B948E807363F")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        [PreserveSig]
        int Activate(
            ref Guid iid,
            uint clsCtx,
            IntPtr activationParams,
            [MarshalAs(UnmanagedType.IUnknown)] out object? iface);
    }

    [ComImport]
    [Guid("5CDF2C82-841E-4546-9722-0CF74078229A")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolume
    {
        [PreserveSig]
        int RegisterControlChangeNotify(
            [MarshalAs(UnmanagedType.Interface)] IAudioEndpointVolumeCallback callback);

        [PreserveSig]
        int UnregisterControlChangeNotify(
            [MarshalAs(UnmanagedType.Interface)] IAudioEndpointVolumeCallback callback);

        [PreserveSig] int GetChannelCount(out uint count);
        [PreserveSig] int SetMasterVolumeLevel(float levelDb, ref Guid eventContext);
        [PreserveSig] int SetMasterVolumeLevelScalar(float level, ref Guid eventContext);
        [PreserveSig] int GetMasterVolumeLevel(out float levelDb);
        [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
        [PreserveSig] int SetChannelVolumeLevel(uint channel, float levelDb, ref Guid eventContext);
        [PreserveSig] int SetChannelVolumeLevelScalar(uint channel, float level, ref Guid eventContext);
        [PreserveSig] int GetChannelVolumeLevel(uint channel, out float levelDb);
        [PreserveSig] int GetChannelVolumeLevelScalar(uint channel, out float level);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid eventContext);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
    }

    [ComImport]
    [Guid("657804FA-D6AD-4496-852A-00B2C7DE9A49")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolumeCallback
    {
        void OnNotify(IntPtr notifyData);
    }

    [ComImport]
    [Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class MMDeviceEnumeratorComObject
    {
    }
}
