using System.Text;
using Aorus15GThermal.Core;

namespace Aorus15GThermal;

public sealed class FileLog
{
    private readonly object _sync = new();
    private readonly string _path;
    private const long MaxBytes = 2 * 1024 * 1024;

    public string Path => _path;

    public FileLog(string path)
    {
        _path = path;
    }

    public void Write(LogEntry entry) => Write(entry.Level.ToString(), entry.Message);

    public void Write(string level, string message)
    {
        lock (_sync)
        {
            try
            {
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(_path)!);
                if (File.Exists(_path) && new FileInfo(_path).Length > MaxBytes)
                    File.Move(_path, _path + ".old", overwrite: true);
                var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{level}] {message}{Environment.NewLine}";
                File.AppendAllText(_path, line, Encoding.UTF8);
            }
            catch
            {
                // El registro nunca debe tumbar la aplicación.
            }
        }
    }
}
