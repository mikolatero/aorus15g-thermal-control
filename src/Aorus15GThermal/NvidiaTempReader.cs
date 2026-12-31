using System.Runtime.InteropServices;
using System.Text;

namespace Aorus15GThermal;

/// <summary>
/// Lectura de la temperatura de la GPU NVIDIA mediante NVAPI en modo usuario.
/// No instala ni carga ningún driver de kernel. Los identificadores de función
/// y la estructura son los mismos que usa el panel original de AORUS.
/// </summary>
public sealed class NvidiaTempReader
{
    private const uint IdInitialize = 22079528u;
    private const uint IdEnumPhysicalGpus = 3853292063u;
    private const uint IdGetThermalSettings = 3814984278u;
    private const uint IdGetFullName = 3471740575u;
    private const int MaxPhysicalGpus = 64;

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int InitializeDelegate();

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int EnumPhysicalGpusDelegate([Out] IntPtr[] handles, out int count);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int GetThermalSettingsDelegate(IntPtr gpuHandle, int sensorIndex, ref ThermalSettings settings);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int GetFullNameDelegate(IntPtr gpuHandle, StringBuilder name);

    [StructLayout(LayoutKind.Sequential, Pack = 8)]
    private struct Sensor
    {
        public int Controller;
        public uint DefaultMinTemp;
        public uint DefaultMaxTemp;
        public uint CurrentTemp;
        public int Target;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 8)]
    private struct ThermalSettings
    {
        public uint Version;
        public uint Count;

        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 3)]
        public Sensor[] Sensors;
    }

    [DllImport("nvapi64.dll", CallingConvention = CallingConvention.Cdecl, EntryPoint = "nvapi_QueryInterface")]
    private static extern IntPtr QueryInterface(uint id);

    private readonly IntPtr _gpuHandle;
    private readonly GetThermalSettingsDelegate? _getThermalSettings;
    private bool _tried;
    private bool _available;
    private string _status = "no consultado";
    private string _gpuName = string.Empty;

    public NvidiaTempReader()
    {
        var nvapiPath = Path.Combine(Environment.SystemDirectory, "nvapi64.dll");
        if (!File.Exists(nvapiPath))
        {
            _status = "nvapi64.dll no presente";
            return;
        }
        try
        {
            var initialize = GetDelegate<InitializeDelegate>(IdInitialize);
            var enumerate = GetDelegate<EnumPhysicalGpusDelegate>(IdEnumPhysicalGpus);
            _getThermalSettings = GetDelegate<GetThermalSettingsDelegate>(IdGetThermalSettings);
            var getFullName = GetDelegate<GetFullNameDelegate>(IdGetFullName);
            if (initialize is null || enumerate is null || _getThermalSettings is null)
            {
                _status = "NVAPI no disponible";
                return;
            }
            var initResult = initialize();
            if (initResult != 0)
            {
                _status = $"NVAPI no disponible (código {initResult})";
                return;
            }
            var handles = new IntPtr[MaxPhysicalGpus];
            var enumResult = enumerate(handles, out var count);
            if (enumResult != 0 || count <= 0)
            {
                _status = $"NVAPI sin GPUs NVIDIA (código {enumResult})";
                return;
            }
            _gpuHandle = handles[0];
            _available = true;
            _status = "activo";
            if (getFullName is not null)
            {
                var name = new StringBuilder(64);
                if (getFullName(_gpuHandle, name) == 0) _gpuName = name.ToString();
            }
        }
        catch (DllNotFoundException)
        {
            _status = "nvapi64.dll no presente";
        }
        catch (EntryPointNotFoundException)
        {
            _status = "nvapi64.dll sin punto de entrada";
        }
        catch (Exception ex)
        {
            _status = "no disponible: " + ex.Message;
        }
    }

    public string Status => _status;
    public string GpuName => _gpuName;

    public bool TryReadTemperature(out double temperature)
    {
        temperature = 0;
        if (_tried && !_available) return false;
        _tried = true;
        if (!_available || _getThermalSettings is null) return false;
        try
        {
            var settings = new ThermalSettings
            {
                Version = (uint)(Marshal.SizeOf<ThermalSettings>() | 0x10000),
                Count = 3,
                Sensors = new Sensor[3]
            };
            var result = _getThermalSettings(_gpuHandle, 15, ref settings);
            if (result != 0)
            {
                _status = $"error de lectura NVAPI (código {result})";
                return false;
            }
            var found = false;
            var best = 0.0;
            var count = Math.Min((int)settings.Count, settings.Sensors.Length);
            // Primero el sensor interno de la GPU; si no aparece, cualquier sensor térmico válido.
            for (var i = 0; i < count; i++)
            {
                var sensor = settings.Sensors[i];
                if (sensor.CurrentTemp is > 1 and < 130 && sensor.Target == 1)
                {
                    temperature = sensor.CurrentTemp;
                    found = true;
                    break;
                }
            }
            if (!found)
            {
                for (var i = 0; i < count; i++)
                {
                    var value = settings.Sensors[i].CurrentTemp;
                    if (value is > 1 and < 130)
                    {
                        best = Math.Max(best, value);
                        found = true;
                    }
                }
                if (found) temperature = best;
            }
            if (found) _status = "activo";
            return found;
        }
        catch (Exception ex)
        {
            _status = "error: " + ex.Message;
            _available = false;
            return false;
        }
    }

    private static T? GetDelegate<T>(uint id) where T : class
    {
        try
        {
            var pointer = QueryInterface(id);
            return pointer == IntPtr.Zero ? null : Marshal.GetDelegateForFunctionPointer<T>(pointer);
        }
        catch
        {
            return null;
        }
    }
}
