using System.Diagnostics;
using System.Net;
using System.Security.AccessControl;
using System.Security.Principal;
using Aorus15GThermal.Core;

namespace Aorus15GThermal;

public enum UpdatePhase
{
    Disabled,
    Idle,
    Checking,
    UpToDate,
    Available,
    Downloading,
    ReadyToInstall,
    Installing,
    Error
}

public sealed record UpdateStatus
{
    public UpdatePhase Phase { get; init; }
    public string Headline { get; init; } = string.Empty;
    public string Detail { get; init; } = string.Empty;
    public UpdateManifest? Manifest { get; init; }
    public double? Progress { get; init; }
    public bool IsInstalledCopy { get; init; }
    public bool IsBusy { get; init; }
    public string? Error { get; init; }
    public DateTimeOffset? LastCheckedUtc { get; init; }
    public Version CurrentVersion { get; init; } = new(0, 0, 0);
    public string CurrentVersionText => UpdateProtocol.VersionText(CurrentVersion);
    public bool CanCheck => !IsBusy && Phase != UpdatePhase.Disabled;
    public bool CanDownload =>
        !IsBusy && IsInstalledCopy && Phase == UpdatePhase.Available && Manifest is not null;
    public bool CanInstall =>
        !IsBusy && IsInstalledCopy && Phase == UpdatePhase.ReadyToInstall && Manifest is not null;
}

public sealed record UpdateCheckResult(bool Attempted, UpdateStatus Status);

public sealed record UpdateLaunchResult(bool Success, string Message);

/// <summary>
/// Orquesta la comprobación, la descarga verificada y el lanzamiento del
/// ayudante que instalará la actualización después de cerrar la app.
/// </summary>
public sealed class UpdateManager : IDisposable
{
    private readonly object _sync = new();
    private readonly FileLog _log;
    private readonly bool _demo;
    private readonly Version _currentVersion;
    private readonly bool _installedCopy;
    private readonly bool _restrictUpdatesDirectory;
    private readonly string _updatesRoot;
    private readonly HttpClient _http;
    private readonly UpdateFeedClient _feed;
    private readonly UpdateDownloader _downloader;
    private readonly SemaphoreSlim _operation = new(1, 1);
    private readonly CancellationTokenSource _disposeCts = new();
    private UpdateStatus _status;
    private UpdateManifest? _manifest;
    private string? _readyInstallerPath;
    private DateTimeOffset? _lastCheckedUtc;
    private int _lastDownloadPercent = -1;
    private bool _disposed;

    public event Action<UpdateStatus>? StatusChanged;

    public UpdateManager(
        FileLog log,
        bool demo,
        Version? currentVersion = null,
        HttpMessageHandler? handler = null,
        string? updatesRoot = null,
        bool? installedCopy = null)
    {
        _log = log ?? throw new ArgumentNullException(nameof(log));
        _demo = demo;
        _currentVersion = UpdateProtocol.Normalize(currentVersion ?? ReadAppVersion());
        _updatesRoot = updatesRoot is not null
            ? Path.GetFullPath(updatesRoot)
            : Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                "Aorus15GThermal",
                "Updates");
        _restrictUpdatesDirectory = updatesRoot is null;
        _installedCopy = !demo && (installedCopy ?? UpdateInstallationDetector.IsInstalledCopy());

        var httpHandler = handler ?? new HttpClientHandler
        {
            AllowAutoRedirect = false,
            AutomaticDecompression = DecompressionMethods.All,
            UseCookies = false
        };
        _http = new HttpClient(httpHandler, disposeHandler: true)
        {
            Timeout = TimeSpan.FromMinutes(10)
        };
        _feed = new UpdateFeedClient(_http);
        _downloader = new UpdateDownloader(_http);

        _status = new UpdateStatus
        {
            Phase = _demo ? UpdatePhase.Disabled : UpdatePhase.Idle,
            Headline = _demo ? "Modo demo" : "Sin comprobar",
            Detail = _demo
                ? "Las actualizaciones no se consultan ni se instalan en modo simulación."
                : "Pulsa Buscar actualizaciones para consultar la última release estable.",
            IsInstalledCopy = _installedCopy,
            CurrentVersion = _currentVersion
        };
    }

    public Version CurrentVersion => _currentVersion;
    public UpdateStatus Status
    {
        get
        {
            lock (_sync) return _status;
        }
    }
    public bool IsBusy => Status.IsBusy;

    public async Task<UpdateCheckResult> CheckAsync(CancellationToken cancellationToken = default)
    {
        if (_demo || _disposed) return new UpdateCheckResult(false, Status);
        if (!await _operation.WaitAsync(0, cancellationToken).ConfigureAwait(false))
            return new UpdateCheckResult(false, Status);

        try
        {
            Publish(
                UpdatePhase.Checking,
                "Buscando actualizaciones…",
                "Consultando la última versión estable publicada en GitHub.");

            using var linked = CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken, _disposeCts.Token);
            UpdateManifest manifest;
            try
            {
                manifest = await _feed.GetManifestAsync(linked.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (_disposeCts.IsCancellationRequested)
            {
                return new UpdateCheckResult(false, Status);
            }
            catch (Exception ex) when (ex is UpdateException or HttpRequestException or IOException)
            {
                return FailCheck(Describe(ex));
            }

            _lastCheckedUtc = DateTimeOffset.UtcNow;
            _lastDownloadPercent = -1;
            if (!UpdateProtocol.IsNewer(manifest.Version, _currentVersion))
            {
                _manifest = null;
                _readyInstallerPath = null;
                Publish(
                    UpdatePhase.UpToDate,
                    $"Estás al día · v{UpdateProtocol.VersionText(_currentVersion)}",
                    "La versión instalada es la más reciente del canal estable.",
                    manifest: null);
                _log.Write("INFO", "Actualizaciones: la app está al día.");
                return new UpdateCheckResult(true, Status);
            }

            _manifest = manifest;
            _readyInstallerPath = null;
            if (_installedCopy)
            {
                var path = GetInstallerPath(manifest);
                try
                {
                    if (await UpdateDownloader.VerifyFileAsync(
                            path,
                            manifest.Installer.Size,
                            manifest.Installer.Sha256,
                            linked.Token).ConfigureAwait(false))
                    {
                        _readyInstallerPath = path;
                        Publish(
                            UpdatePhase.ReadyToInstall,
                            $"Actualización v{manifest.VersionText} lista",
                            ReadyDetail(manifest),
                            manifest);
                        _log.Write("INFO",
                            $"Actualizaciones: v{manifest.VersionText} ya estaba descargada y verificada.");
                        return new UpdateCheckResult(true, Status);
                    }
                    if (File.Exists(path)) File.Delete(path);
                }
                catch (OperationCanceledException) when (_disposeCts.IsCancellationRequested)
                {
                    return new UpdateCheckResult(false, Status);
                }
                catch (Exception ex)
                {
                    _log.Write("WARN", "Actualizaciones: no se pudo revisar la descarga anterior: " + ex.Message);
                }
            }

            Publish(
                UpdatePhase.Available,
                $"Nueva versión v{manifest.VersionText} disponible",
                _installedCopy
                    ? "Pulsa Descargar para obtener el instalador. Se verificará su SHA-256 antes de ofrecerte instalarlo."
                    : "Esta copia es portátil. Abre la release y ejecuta el instalador nuevo para actualizarla.",
                manifest);
            _log.Write("INFO",
                $"Actualizaciones: disponible v{manifest.VersionText}; instalada v{UpdateProtocol.VersionText(_currentVersion)}.");
            return new UpdateCheckResult(true, Status);
        }
        finally
        {
            _operation.Release();
        }
    }

    public async Task<bool> DownloadAsync(CancellationToken cancellationToken = default)
    {
        if (_demo || _disposed || !_installedCopy) return false;
        if (!await _operation.WaitAsync(0, cancellationToken).ConfigureAwait(false)) return false;

        try
        {
            var manifest = _manifest;
            var status = Status;
            if (manifest is null || status.Phase != UpdatePhase.Available) return false;

            var path = GetInstallerPath(manifest);
            _lastDownloadPercent = -1;
            Publish(
                UpdatePhase.Downloading,
                $"Descargando v{manifest.VersionText}…",
                "0 %",
                manifest,
                progress: 0);

            using var linked = CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken, _disposeCts.Token);
            try
            {
                EnsureUpdatesDirectory();
                var versionDirectory = Path.GetDirectoryName(path)!;
                EnsureUpdatesDirectory(versionDirectory);

                if (File.Exists(path))
                {
                    if (await UpdateDownloader.VerifyFileAsync(
                            path,
                            manifest.Installer.Size,
                            manifest.Installer.Sha256,
                            linked.Token).ConfigureAwait(false))
                    {
                        _readyInstallerPath = path;
                        Publish(
                            UpdatePhase.ReadyToInstall,
                            $"Actualización v{manifest.VersionText} lista",
                            ReadyDetail(manifest),
                            manifest);
                        return true;
                    }
                    File.Delete(path);
                }

                var progress = new InlineProgress<UpdateDownloadProgress>(OnDownloadProgress);
                await _downloader.DownloadAsync(manifest, path, progress, linked.Token).ConfigureAwait(false);
                _readyInstallerPath = path;
                Publish(
                    UpdatePhase.ReadyToInstall,
                    $"Actualización v{manifest.VersionText} lista",
                    ReadyDetail(manifest),
                    manifest,
                    progress: 1);
                _log.Write("INFO",
                    $"Actualizaciones: v{manifest.VersionText} descargada y verificada (SHA-256 correcto).");
                return true;
            }
            catch (OperationCanceledException) when (_disposeCts.IsCancellationRequested)
            {
                return false;
            }
            catch (OperationCanceledException)
            {
                _log.Write("WARN", "Actualizaciones: descarga cancelada.");
                Publish(
                    UpdatePhase.Available,
                    $"Nueva versión v{manifest.VersionText} disponible",
                    "Descarga cancelada. Puedes volver a intentarlo cuando quieras.",
                    manifest,
                    error: "Descarga cancelada.");
                return false;
            }
            catch (Exception ex)
            {
                _log.Write("ERROR", "Actualizaciones: fallo de descarga: " + ex.Message);
                Publish(
                    UpdatePhase.Available,
                    $"Nueva versión v{manifest.VersionText} disponible",
                    "No se pudo descargar ni verificar el instalador: " + Describe(ex),
                    manifest,
                    error: Describe(ex));
                return false;
            }
        }
        finally
        {
            _operation.Release();
        }
    }

    public async Task<UpdateLaunchResult> LaunchInstallerAsync(
        int parentProcessId,
        string applicationPath,
        CancellationToken cancellationToken = default)
    {
        if (_demo || _disposed || !_installedCopy)
            return new UpdateLaunchResult(false, "La actualización automática solo está disponible en una copia instalada.");
        if (!await _operation.WaitAsync(0, cancellationToken).ConfigureAwait(false))
            return new UpdateLaunchResult(false, "Ya hay una operación de actualización en curso.");

        var manifest = _manifest;
        try
        {
            if (Status.Phase != UpdatePhase.ReadyToInstall || manifest is null ||
                string.IsNullOrWhiteSpace(_readyInstallerPath))
                return new UpdateLaunchResult(false, "No hay una actualización lista para instalar.");

            Publish(
                UpdatePhase.Installing,
                $"Preparando la instalación de v{manifest.VersionText}…",
                "Verificando de nuevo el instalador y el ayudante.",
                manifest);

            using var linked = CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken, _disposeCts.Token);
            try
            {
                var installerPath = Path.GetFullPath(_readyInstallerPath);
                if (!await UpdateDownloader.VerifyFileAsync(
                        installerPath,
                        manifest.Installer.Size,
                        manifest.Installer.Sha256,
                        linked.Token).ConfigureAwait(false))
                    throw new UpdateException("El instalador descargado ya no coincide con el manifiesto.");

                if (string.IsNullOrWhiteSpace(applicationPath) || !File.Exists(applicationPath))
                    throw new UpdateException("No se encontró el ejecutable de la aplicación.");
                if (parentProcessId <= 0)
                    throw new UpdateException("El identificador del proceso no es válido.");

                var appDirectory = Path.GetDirectoryName(Path.GetFullPath(applicationPath))!;
                var helperSource = Path.Combine(appDirectory, UpdateProtocol.UpdaterFileName);
                if (!File.Exists(helperSource))
                    throw new UpdateException(
                        "No se encontró el ayudante de actualización. Reinstala la aplicación con el instalador 1.5.0 o posterior.");

                EnsureUpdatesDirectory();
                var helperDestination = Path.Combine(_updatesRoot, UpdateProtocol.UpdaterFileName);
                if (File.Exists(helperDestination)) File.Delete(helperDestination);
                File.Copy(helperSource, helperDestination, overwrite: false);

                var sourceHash = await UpdateDownloader.ComputeSha256Async(helperSource, linked.Token)
                    .ConfigureAwait(false);
                var destinationHash = await UpdateDownloader.ComputeSha256Async(helperDestination, linked.Token)
                    .ConfigureAwait(false);
                if (!string.Equals(sourceHash, destinationHash, StringComparison.Ordinal))
                    throw new UpdateException("La copia del ayudante de actualización no se pudo verificar.");

                var start = new ProcessStartInfo
                {
                    FileName = helperDestination,
                    WorkingDirectory = _updatesRoot,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                start.ArgumentList.Add("--installer");
                start.ArgumentList.Add(installerPath);
                start.ArgumentList.Add("--sha256");
                start.ArgumentList.Add(manifest.Installer.Sha256);
                start.ArgumentList.Add("--version");
                start.ArgumentList.Add(manifest.VersionText);
                start.ArgumentList.Add("--parent-pid");
                start.ArgumentList.Add(parentProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture));
                start.ArgumentList.Add("--app");
                start.ArgumentList.Add(Path.GetFullPath(applicationPath));

                var helperProcess = Process.Start(start);
                if (helperProcess is null)
                    throw new UpdateException("No se pudo iniciar el ayudante de actualización.");
                helperProcess.Dispose();
                _log.Write("INFO",
                    $"Actualizaciones: ayudante iniciado para v{manifest.VersionText}; la app se cerrará ahora.");
                Publish(
                    UpdatePhase.Installing,
                    $"Instalando v{manifest.VersionText}…",
                    "La app se cerrará, se instalará la nueva versión y se volverá a abrir automáticamente.",
                    manifest);
                return new UpdateLaunchResult(true, "Ayudante de actualización iniciado.");
            }
            catch (OperationCanceledException) when (_disposeCts.IsCancellationRequested)
            {
                return new UpdateLaunchResult(false, "Operación cancelada.");
            }
            catch (Exception ex)
            {
                _readyInstallerPath = null;
                _log.Write("ERROR", "Actualizaciones: no se pudo preparar la instalación: " + ex.Message);
                Publish(
                    UpdatePhase.Available,
                    $"Nueva versión v{manifest.VersionText} disponible",
                    "No se pudo iniciar la actualización: " + Describe(ex),
                    manifest,
                    error: Describe(ex));
                return new UpdateLaunchResult(false, Describe(ex));
            }
        }
        finally
        {
            _operation.Release();
        }
    }

    private UpdateCheckResult FailCheck(string error)
    {
        _lastCheckedUtc = DateTimeOffset.UtcNow;
        _manifest = null;
        _readyInstallerPath = null;
        Publish(
            UpdatePhase.Error,
            "No se pudo comprobar la actualización",
            error + " Se volverá a intentar en la próxima comprobación programada o cuando pulses Buscar actualizaciones.",
            manifest: null,
            error: error);
        _log.Write("WARN", "Actualizaciones: no se pudo comprobar: " + error);
        return new UpdateCheckResult(true, Status);
    }

    private void OnDownloadProgress(UpdateDownloadProgress progress)
    {
        if (_disposed) return;
        var percent = (int)Math.Floor(progress.Fraction * 100);
        if (percent == _lastDownloadPercent) return;
        lock (_sync)
        {
            if (_disposed || _status.Phase != UpdatePhase.Downloading) return;
            _lastDownloadPercent = percent;
        }
        Publish(
            UpdatePhase.Downloading,
            $"Descargando v{_manifest?.VersionText}…",
            $"{percent} % · {FormatBytes(progress.BytesReceived)} de {FormatBytes(progress.TotalBytes)}",
            _manifest,
            progress.Fraction);
    }

    private string ReadyDetail(UpdateManifest manifest) =>
        $"Instalador verificado con SHA-256. Pulsa Instalar y reiniciar para cerrar la app, instalar v{manifest.VersionText} y volver a abrirla.";

    public string GetInstallerPath(UpdateManifest manifest) =>
        Path.Combine(_updatesRoot, manifest.VersionText, manifest.Installer.FileName);

    private void Publish(
        UpdatePhase phase,
        string headline,
        string detail,
        UpdateManifest? manifest = null,
        double? progress = null,
        string? error = null)
    {
        UpdateStatus status;
        lock (_sync)
        {
            if (_disposed) return;
            _manifest = manifest;
            _status = new UpdateStatus
            {
                Phase = phase,
                Headline = headline,
                Detail = detail,
                Manifest = manifest,
                Progress = progress,
                IsInstalledCopy = _installedCopy,
                IsBusy = phase is UpdatePhase.Checking or UpdatePhase.Downloading or UpdatePhase.Installing,
                Error = error,
                LastCheckedUtc = _lastCheckedUtc,
                CurrentVersion = _currentVersion
            };
            status = _status;
        }
        try { StatusChanged?.Invoke(status); } catch { }
    }

    private void EnsureUpdatesDirectory(string? directory = null)
    {
        var path = directory ?? _updatesRoot;
        Directory.CreateDirectory(path);
        if (_restrictUpdatesDirectory) RestrictToAdministrators(path);
    }

    /// <summary>
    /// La carpeta de descargas no debe ser escribible por usuarios estándar:
    /// el ayudante ejecuta el instalador con el token elevado de la app.
    /// </summary>
    private static void RestrictToAdministrators(string directory)
    {
        var admins = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
        var system = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
        var inheritance = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;
        var security = new DirectorySecurity();
        security.SetAccessRuleProtection(true, false);
        security.AddAccessRule(new FileSystemAccessRule(
            admins, FileSystemRights.FullControl, inheritance, PropagationFlags.None, AccessControlType.Allow));
        security.AddAccessRule(new FileSystemAccessRule(
            system, FileSystemRights.FullControl, inheritance, PropagationFlags.None, AccessControlType.Allow));
        new DirectoryInfo(directory).SetAccessControl(security);
    }

    private static string Describe(Exception ex)
    {
        if (ex is UpdateException or HttpRequestException or IOException or UnauthorizedAccessException)
            return ex.Message;
        return "Error inesperado: " + ex.Message;
    }

    private static string FormatBytes(long bytes)
    {
        if (bytes >= 1024L * 1024) return $"{bytes / (1024d * 1024d):0.0} MB";
        if (bytes >= 1024) return $"{bytes / 1024d:0.0} KB";
        return $"{bytes} B";
    }

    private static Version ReadAppVersion()
    {
        var version = typeof(UpdateManager).Assembly.GetName().Version;
        return UpdateProtocol.Normalize(version);
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed) return;
            _disposed = true;
        }
        try { _disposeCts.Cancel(); } catch { }
        try { _http.Dispose(); } catch { }
        // El semáforo y el CTS son pequeños y pueden estar siendo usados por una
        // comprobación en segundo plano; no se liberan mientras siga viva.
    }

    private sealed class InlineProgress<T> : IProgress<T>
    {
        private readonly Action<T> _handler;
        public InlineProgress(Action<T> handler) => _handler = handler;
        public void Report(T value) => _handler(value);
    }
}

public static class UpdateInstallationDetector
{
    /// <summary>
    /// La copia instalada por Inno Setup contiene unins000.exe. Un ZIP portátil
    /// no lo contiene y no se modifica en caliente.
    /// </summary>
    public static bool IsInstalledLayout(string? appDirectory)
    {
        if (string.IsNullOrWhiteSpace(appDirectory)) return false;
        try
        {
            var fullPath = Path.GetFullPath(appDirectory);
            if (!Directory.Exists(fullPath)) return false;
            return File.Exists(Path.Combine(fullPath, "unins000.exe"));
        }
        catch
        {
            return false;
        }
    }

    public static bool IsInstalledCopy()
    {
        try
        {
            var processPath = Environment.ProcessPath;
            return !string.IsNullOrWhiteSpace(processPath) &&
                   IsInstalledLayout(Path.GetDirectoryName(processPath));
        }
        catch
        {
            return false;
        }
    }
}
