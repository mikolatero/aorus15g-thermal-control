using Aorus15GThermal;

var logPath = Path.Combine(Path.GetTempPath(), "aorus15g-sensorprobe.log");
var log = new FileLog(logPath);
Console.OutputEncoding = System.Text.Encoding.UTF8;

using var firmware = new WmiFirmware();
Console.WriteLine("WMI disponible: " + firmware.IsAvailable);
Console.WriteLine("Estado WMI: " + firmware.StatusDetail);
var readings = firmware.ReadSensors();
Console.WriteLine($"Lecturas firmware: CPU={readings.CpuTemp}, GPU={readings.GpuTemp}, Fan1={readings.Fan1Rpm}, Fan2={readings.Fan2Rpm}");
if (readings.Errors.Count > 0) Console.WriteLine("Errores de lectura: " + string.Join(" | ", readings.Errors.Take(3)));
var diag = firmware.CollectDiagnostics();
Console.WriteLine($"Diagnóstico: conectado={diag.Connected}, Set={diag.SetAvailable}, Get={diag.GetAvailable}, avisos={string.Join(" | ", diag.Warnings.Take(2))}");

using var feed = new WindowsSensorFeed(log);
var frame = feed.Read(readings);
Console.WriteLine($"SensorFeed: CPU={frame.CpuTemp}, GPU={frame.GpuTemp}, Fan1={frame.Fan1Rpm}, Fan2={frame.Fan2Rpm}, RAM={frame.RamUsedGb:0.0}/{frame.RamTotalGb:0.0}, fuente={frame.Source}");
Console.WriteLine("LibreHardwareMonitor: " + feed.LhmStatus);
Console.WriteLine("ACPI térmico: " + feed.AcpiStatus);
Console.WriteLine("Registro: " + logPath);
