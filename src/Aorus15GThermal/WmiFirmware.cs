using System.Globalization;
using System.Management;
using Aorus15GThermal.Core;

namespace Aorus15GThermal;

public sealed class WmiFirmware : IFirmware
{
    private readonly object _sync = new();
    private ManagementScope? _scope;
    private ManagementClass? _setClass;
    private ManagementClass? _getClass;
    private readonly List<ManagementObject> _setInstances = new();
    private readonly List<ManagementObject> _getInstances = new();
    private readonly Dictionary<string, DateTime> _methodBlockedUntil = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, DateTime> _sensorNextRetry = new(StringComparer.OrdinalIgnoreCase);
    private bool _connected;
    private DateTime _nextConnectAttempt = DateTime.MinValue;
    private string _status = "WMI sin conectar";
    private static readonly IReadOnlyDictionary<string, object> EmptyArgs = new Dictionary<string, object>();

    public bool IsSimulation => false;

    public bool IsAvailable
    {
        get
        {
            lock (_sync) return _connected && _setClass is not null;
        }
    }

    public string StatusDetail
    {
        get
        {
            lock (_sync) return _status;
        }
    }

    public FirmwareResult Invoke(string method, IReadOnlyDictionary<string, object>? args)
    {
        lock (_sync)
        {
            if (!EnsureConnectedLocked())
                return FirmwareResult.Fail(_status);
            if (_setClass is null)
                return FirmwareResult.Fail("GB_WMIACPI_Set no está disponible.");

            var now = DateTime.UtcNow;
            if (_methodBlockedUntil.TryGetValue(method, out var blockedUntil) && blockedUntil > now)
                return FirmwareResult.Fail("método no disponible temporalmente");

            var result = InvokeCoreLocked(_setClass, _setInstances, method, args, out var lastException);
            if (result.Ok)
            {
                _methodBlockedUntil.Remove(method);
                _status = "WMI conectado · GB_WMIACPI_Set operativo";
                return result;
            }

            if (lastException is not null && !IsMethodLevel(lastException))
            {
                ResetConnectionLocked("Conexión WMI perdida; se reintentará automáticamente");
            }
            else
            {
                // Un método ausente o que el ACPI rechaza se bloquea unos minutos
                // para no castigar el EC con llamadas repetidas.
                _methodBlockedUntil[method] = now.AddMinutes(2);
            }
            return result;
        }
    }

    public FirmwareReadings ReadSensors()
    {
        var readings = new FirmwareReadings();
        lock (_sync)
        {
            if (!EnsureConnectedLocked() || _getClass is null)
            {
                readings.PrimaryError = _getClass is null
                    ? "GB_WMIACPI_Get no disponible: " + _status
                    : _status;
                readings.Errors.Add(readings.PrimaryError);
                return readings;
            }

            var cpu = ReadSensorValueLocked("getCpuTemp", out var cpuError);
            if (IsPlausibleTemperature(cpu))
            {
                readings.CpuTemp = cpu;
                readings.Raw["getCpuTemp"] = cpu!.Value;
            }
            else if (!string.IsNullOrWhiteSpace(cpuError))
            {
                readings.Errors.Add("getCpuTemp: " + cpuError);
            }

            var gpuError1 = string.Empty;
            var gpu1 = ReadSensorValueLocked("getGpuTemp1", out gpuError1);
            if (IsPlausibleTemperature(gpu1))
            {
                readings.GpuTemp = gpu1;
                readings.Raw["getGpuTemp1"] = gpu1!.Value;
            }
            else
            {
                var gpu2 = ReadSensorValueLocked("getGpuTemp2", out var gpuError2);
                if (IsPlausibleTemperature(gpu2))
                {
                    readings.GpuTemp = gpu2;
                    readings.Raw["getGpuTemp2"] = gpu2!.Value;
                }
                else
                {
                    if (!string.IsNullOrWhiteSpace(gpuError1)) readings.Errors.Add("getGpuTemp1: " + gpuError1);
                    if (!string.IsNullOrWhiteSpace(gpuError2)) readings.Errors.Add("getGpuTemp2: " + gpuError2);
                }
            }

            var fan1 = ReadSensorValueLocked("getRpm1", out var fanError1);
            if (IsPlausibleRpm(fan1))
            {
                readings.Fan1Rpm = fan1;
                readings.Raw["getRpm1"] = fan1!.Value;
            }
            else if (!string.IsNullOrWhiteSpace(fanError1))
            {
                readings.Errors.Add("getRpm1: " + fanError1);
            }

            var fan2 = ReadSensorValueLocked("getRpm2", out var fanError2);
            if (IsPlausibleRpm(fan2))
            {
                readings.Fan2Rpm = fan2;
                readings.Raw["getRpm2"] = fan2!.Value;
            }
            else if (!string.IsNullOrWhiteSpace(fanError2))
            {
                readings.Errors.Add("getRpm2: " + fanError2);
            }

            if (readings.CpuTemp is null && readings.GpuTemp is null && readings.Errors.Count > 0)
                readings.PrimaryError = readings.Errors[0];
        }
        return readings;
    }

    public void RefreshConnection()
    {
        lock (_sync)
        {
            _methodBlockedUntil.Clear();
            _sensorNextRetry.Clear();
            ResetConnectionLocked("Reconectando WMI…");
            _nextConnectAttempt = DateTime.MinValue;
        }
    }

    public WmiDiagnostics CollectDiagnostics()
    {
        var report = new WmiDiagnostics();
        lock (_sync)
        {
            _methodBlockedUntil.Clear();
            _sensorNextRetry.Clear();
            _nextConnectAttempt = DateTime.MinValue;
            if (!EnsureConnectedLocked())
            {
                report.Status = _status;
                report.Warnings.Add(_status);
                return report;
            }

            report.Connected = _connected;
            report.Status = _status;
            report.SetAvailable = _setClass is not null;
            report.GetAvailable = _getClass is not null;
            report.SetInstanceCount = _setInstances.Count;
            report.GetInstanceCount = _getInstances.Count;
            foreach (var instance in _setInstances.Concat(_getInstances))
                report.Instances.Add(InstanceName(instance));

            DescribeMethodsLocked(_setClass, "GB_WMIACPI_Set", report.SetMethods, report.Warnings);
            DescribeMethodsLocked(_getClass, "GB_WMIACPI_Get", report.GetMethods, report.Warnings);

            if (_getClass is not null)
            {
                foreach (var method in new[]
                         {
                             "getCpuTemp", "getGpuTemp1", "getGpuTemp2", "getRpm1", "getRpm2",
                             "GetFanHealth", "GetFanAdjustStatus", "GetAutoFanStatus",
                             "GetFixedFanStatus", "GetFixedFanSpeed", "GetStepFanStatus"
                         })
                {
                    var result = InvokeCoreLocked(_getClass, _getInstances, method, EmptyArgs, out _);
                    report.GetterResults[method] = result.Ok
                        ? FormatOutputs(result.Values)
                        : "ERROR: " + result.Error;
                }
            }
        }
        return report;
    }

    private bool EnsureConnectedLocked()
    {
        if (_connected && (_setClass is not null || _getClass is not null)) return true;
        var now = DateTime.UtcNow;
        if (now < _nextConnectAttempt) return false;
        _nextConnectAttempt = now.AddSeconds(8);

        try
        {
            var options = new ConnectionOptions
            {
                EnablePrivileges = true,
                Impersonation = ImpersonationLevel.Impersonate,
                Timeout = TimeSpan.FromSeconds(6)
            };
            _scope = new ManagementScope(@"\\.\root\WMI", options);
            _scope.Connect();
        }
        catch (Exception ex)
        {
            _status = "WMI no disponible: " + ex.Message;
            _connected = false;
            return false;
        }

        var errors = new List<string>();
        _setClass = TryGetClassLocked("GB_WMIACPI_Set", _setInstances, errors);
        _getClass = TryGetClassLocked("GB_WMIACPI_Get", _getInstances, errors);
        _connected = _setClass is not null || _getClass is not null;
        if (_connected)
        {
            _nextConnectAttempt = DateTime.MinValue;
            _status = $"WMI conectado · Set={( _setClass is null ? "ausente" : "OK")} · Get={(_getClass is null ? "ausente" : "OK")}";
        }
        else
        {
            _status = "Clases GB_WMIACPI no disponibles en root\\WMI" +
                      (errors.Count > 0 ? ": " + string.Join(" | ", errors.Take(2)) : string.Empty);
        }
        return _connected;
    }

    private ManagementClass? TryGetClassLocked(string className, List<ManagementObject> instances, List<string> errors)
    {
        try
        {
            var mc = new ManagementClass(_scope!, new ManagementPath(className), null);
            using var collection = mc.GetInstances();
            foreach (ManagementObject instance in collection)
                instances.Add(instance);
            return mc;
        }
        catch (Exception ex)
        {
            errors.Add($"{className}: {ex.Message}");
            return null;
        }
    }

    private FirmwareResult InvokeCoreLocked(
        ManagementClass? managementClass,
        List<ManagementObject> instances,
        string method,
        IReadOnlyDictionary<string, object>? args,
        out Exception? lastException)
    {
        lastException = null;
        if (managementClass is null)
            return FirmwareResult.Fail("clase WMI no disponible");

        var errors = new List<string>();
        // El proveedor ACPI puede exponer varias instancias y no siempre la
        // primera es la que responde. Se prueban todas y, por último, la clase.
        foreach (var instance in instances)
        {
            if (TryInvokeOnObjectLocked(instance, managementClass, method, args, out var result, out var ex))
                return result;
            lastException = ex;
            if (!string.IsNullOrWhiteSpace(result.Error)) errors.Add(result.Error!);
        }

        if (TryInvokeOnObjectLocked(null, managementClass, method, args, out var classResult, out var classEx))
            return classResult;
        lastException ??= classEx;
        if (!string.IsNullOrWhiteSpace(classResult.Error)) errors.Add(classResult.Error!);
        var message = errors.Count > 0 ? string.Join(" | ", errors.Distinct().Take(2)) : "error desconocido";
        return FirmwareResult.Fail(message);
    }

    private static bool TryInvokeOnObjectLocked(
        ManagementObject? instance,
        ManagementClass managementClass,
        string method,
        IReadOnlyDictionary<string, object>? args,
        out FirmwareResult result,
        out Exception? exception)
    {
        result = FirmwareResult.Fail("sin resultado");
        exception = null;
        try
        {
            using var inParameters = instance is not null
                ? instance.GetMethodParameters(method)
                : managementClass.GetMethodParameters(method);
            if (args is not null)
            {
                foreach (var pair in args)
                {
                    var property = inParameters.Properties[pair.Key];
                    if (property is null)
                        throw new InvalidOperationException($"Parámetro desconocido '{pair.Key}' en {method}");
                    inParameters[pair.Key] = ConvertForCim(pair.Value, property.Type);
                }
            }

            using var output = instance is not null
                ? instance.InvokeMethod(method, inParameters, null)
                : managementClass.InvokeMethod(method, inParameters, null);
            var values = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            if (output is not null)
            {
                foreach (PropertyData property in output.Properties)
                    values[property.Name] = property.Value;
            }
            result = FirmwareResult.Success(values);
            return true;
        }
        catch (Exception ex)
        {
            exception = ex;
            result = FirmwareResult.Fail(ex.Message);
            return false;
        }
    }

    private static object ConvertForCim(object value, CimType type) => type switch
    {
        CimType.UInt8 => Convert.ToByte(value, CultureInfo.InvariantCulture),
        CimType.UInt16 => Convert.ToUInt16(value, CultureInfo.InvariantCulture),
        CimType.UInt32 => Convert.ToUInt32(value, CultureInfo.InvariantCulture),
        CimType.UInt64 => Convert.ToUInt64(value, CultureInfo.InvariantCulture),
        CimType.SInt8 => Convert.ToSByte(value, CultureInfo.InvariantCulture),
        CimType.SInt16 => Convert.ToInt16(value, CultureInfo.InvariantCulture),
        CimType.SInt32 => Convert.ToInt32(value, CultureInfo.InvariantCulture),
        CimType.SInt64 => Convert.ToInt64(value, CultureInfo.InvariantCulture),
        CimType.Boolean => Convert.ToBoolean(value, CultureInfo.InvariantCulture),
        CimType.String => Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty,
        _ => value
    };

    private double? ReadSensorValueLocked(string method, out string? error)
    {
        error = null;
        if (_getClass is null)
        {
            error = "GB_WMIACPI_Get no disponible";
            return null;
        }

        var now = DateTime.UtcNow;
        if (_sensorNextRetry.TryGetValue(method, out var retryAt) && retryAt > now)
            return null;

        var result = InvokeCoreLocked(_getClass, _getInstances, method, EmptyArgs, out var ex);
        if (!result.Ok)
        {
            error = result.Error;
            _sensorNextRetry[method] = now.AddSeconds(15);
            if (ex is not null && !IsMethodLevel(ex))
                ResetConnectionLocked("Conexión WMI perdida durante la lectura; se reintentará");
            return null;
        }

        _sensorNextRetry.Remove(method);
        if (result.Values.TryGetValue("Data", out var raw) && raw is not null)
        {
            try
            {
                return Convert.ToDouble(raw, CultureInfo.InvariantCulture);
            }
            catch
            {
                error = "salida Data no numérica";
                return null;
            }
        }

        error = "el método no devolvió Data";
        return null;
    }

    private static bool IsPlausibleTemperature(double? value) => value is > 1 and < 125;
    private static bool IsPlausibleRpm(double? value) => value is >= 0 and <= 12000;

    private static bool IsMethodLevel(Exception exception)
    {
        if (exception is not ManagementException management) return false;
        return management.ErrorCode is
            ManagementStatus.NotFound or
            ManagementStatus.InvalidMethod or
            ManagementStatus.MethodNotImplemented or
            ManagementStatus.InvalidMethodParameters or
            ManagementStatus.Failed or
            ManagementStatus.NotSupported;
    }

    private void ResetConnectionLocked(string status)
    {
        foreach (var instance in _setInstances) instance.Dispose();
        foreach (var instance in _getInstances) instance.Dispose();
        _setInstances.Clear();
        _getInstances.Clear();
        _setClass = null;
        _getClass = null;
        _scope = null;
        _connected = false;
        _status = status;
        _sensorNextRetry.Clear();
    }

    private static string InstanceName(ManagementObject instance)
    {
        try
        {
            return instance["InstanceName"]?.ToString() ?? instance.Path?.RelativePath ?? instance.ToString() ?? "?";
        }
        catch
        {
            return "?";
        }
    }

    private static void DescribeMethodsLocked(
        ManagementClass? managementClass,
        string className,
        List<string> methods,
        List<string> warnings)
    {
        if (managementClass is null)
        {
            warnings.Add(className + ": clase ausente");
            return;
        }
        try
        {
            foreach (MethodData method in managementClass.Methods)
            {
                var parameters = new List<string>();
                try
                {
                    if (method.InParameters is not null)
                    {
                        foreach (PropertyData property in method.InParameters.Properties)
                            parameters.Add($"{property.Name}:{property.Type}");
                    }
                }
                catch
                {
                }
                methods.Add($"{method.Name}({string.Join(", ", parameters)})");
                method.InParameters?.Dispose();
                method.OutParameters?.Dispose();
            }
            methods.Sort(StringComparer.OrdinalIgnoreCase);
        }
        catch (Exception ex)
        {
            warnings.Add($"{className}: no se pudo enumerar Methods ({ex.Message})");
        }
    }

    private static string FormatOutputs(Dictionary<string, object?> values)
    {
        if (values.Count == 0) return "(sin salida)";
        return string.Join("; ", values.Select(pair =>
            $"{pair.Key}={Convert.ToString(pair.Value, CultureInfo.InvariantCulture) ?? "null"}"));
    }

    public void Dispose()
    {
        lock (_sync)
        {
            ResetConnectionLocked("WMI cerrado");
        }
    }
}

public sealed class WmiDiagnostics
{
    public bool Connected { get; set; }
    public bool SetAvailable { get; set; }
    public bool GetAvailable { get; set; }
    public int SetInstanceCount { get; set; }
    public int GetInstanceCount { get; set; }
    public string Status { get; set; } = string.Empty;
    public List<string> Instances { get; } = new();
    public List<string> SetMethods { get; } = new();
    public List<string> GetMethods { get; } = new();
    public List<string> Warnings { get; } = new();
    public Dictionary<string, string> GetterResults { get; } = new(StringComparer.OrdinalIgnoreCase);
}
