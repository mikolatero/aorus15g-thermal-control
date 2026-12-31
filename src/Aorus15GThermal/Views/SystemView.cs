using Aorus15GThermal.Core;
using Aorus15GThermal.UI;

namespace Aorus15GThermal.Views;

public sealed class SystemView : UserControl
{
    private readonly MainForm _host;
    private readonly CardPanel _interfaceCard;
    private readonly CardPanel _powerCard;
    private readonly CardPanel _logCard;
    private readonly Label _interfaceTitle;
    private readonly Label _hudLabel;
    private readonly Label _hudHint;
    private readonly ToggleSwitch _hudToggle;
    private readonly Panel _interfaceSeparator;
    private readonly Label _startLabel;
    private readonly Label _startHint;
    private readonly Label _startStatus;
    private readonly ToggleSwitch _startToggle;
    private readonly Label _powerTitle;
    private readonly Label _powerHint;
    private readonly Label _powerMapping;
    private readonly Label _powerCurrent;
    private readonly Label _powerStatus;
    private readonly ToggleSwitch _powerLinkToggle;
    private readonly Label _logTitle;
    private readonly Label _logHint;
    private readonly Label _logStatus;
    private readonly Label _logSamples;
    private readonly Label _logSummary;
    private readonly Label _logPath;
    private readonly Label _logError;
    private readonly ToggleSwitch _logToggle;
    private readonly ThemedButton _exportButton;
    private readonly ThemedButton _folderButton;
    private readonly CardPanel _updateCard;
    private readonly Label _updateTitle;
    private readonly Label _updateAutoLabel;
    private readonly ToggleSwitch _updateAutoToggle;
    private readonly Label _updateVersion;
    private readonly Label _updateStatus;
    private readonly Label _updateDetail;
    private readonly ThemedProgressBar _updateProgress;
    private readonly Label _updateLast;
    private readonly ThemedButton _updateCheckButton;
    private readonly ThemedButton _updateActionButton;
    private readonly System.Windows.Forms.Timer _refreshTimer;
    private bool _syncing;
    private bool _startBusy;
    private bool _updateActionBusy;

    public SystemView(MainForm host)
    {
        _host = host;
        BackColor = Theme.Bg;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);

        _interfaceCard = new CardPanel { BackColor = Theme.Card };
        _interfaceTitle = CardLabel("HUD E INICIO CON WINDOWS", Theme.Font(10.5f, FontStyle.Bold), Theme.Text);
        _hudLabel = CardLabel("HUD compacto siempre encima", Theme.Font(9.5f, FontStyle.Bold), Theme.Text);
        _hudHint = CardLabel(
            "Muestra CPU, GPU, perfil, salida y RPM en una ventana pequeña que no se activa al aparecer. " +
            "Se arrastra con el ratón; doble clic abre esta ventana y el botón derecho muestra los perfiles.",
            Theme.Font(8.25f), Theme.Muted);
        _hudToggle = new ToggleSwitch { BackColor = Theme.Card };
        _hudToggle.CheckedChanged += (_, _) =>
        {
            if (_syncing) return;
            _host.SetHudEnabled(_hudToggle.Checked);
            UpdateHudText();
        };
        _interfaceSeparator = new Panel { BackColor = Theme.BorderSoft, Height = 1 };
        _startLabel = CardLabel("Iniciar con Windows en la bandeja", Theme.Font(9.5f, FontStyle.Bold), Theme.Text);
        _startHint = CardLabel(
            "Crea una tarea programada al iniciar sesión para tu usuario, con privilegios altos y sin pedir UAC. " +
            "La app arranca oculta en la bandeja; solo está disponible desde el ejecutable publicado.",
            Theme.Font(8.25f), Theme.Muted);
        _startStatus = CardLabel("Consultando tarea programada…", Theme.Font(8.15f), Theme.Muted);
        _startToggle = new ToggleSwitch { BackColor = Theme.Card };
        _startToggle.CheckedChanged += async (_, _) => await OnStartWithWindowsChangedAsync();
        _interfaceCard.Controls.AddRange(new Control[]
        {
            _interfaceTitle, _hudLabel, _hudHint, _hudToggle, _interfaceSeparator,
            _startLabel, _startHint, _startStatus, _startToggle
        });

        _powerCard = new CardPanel { BackColor = Theme.Card };
        _powerTitle = CardLabel("PERFIL DE ENERGÍA DE WINDOWS", Theme.Font(10.5f, FontStyle.Bold), Theme.Text);
        _powerHint = CardLabel(
            "Enlaza el modo de energía de Windows con el perfil de ventiladores activo. Afecta al rendimiento y al " +
            "consumo de todo el sistema; no modifica el perfil del firmware ni los límites de potencia.",
            Theme.Font(8.25f), Theme.Muted);
        _powerMapping = CardLabel(
            "Silencioso → Mejor eficiencia\n" +
            "Normal · Manual · Auto limitado · Mi curva → Equilibrado\n" +
            "Gaming · Turbo → Mejor rendimiento",
            Theme.Font(8.6f, FontStyle.Bold), Theme.Text);
        _powerCurrent = CardLabel("Modo actual de Windows: —", Theme.Font(9f), Theme.Muted);
        _powerStatus = CardLabel(
            "El modo original de Windows se restaura al desactivar el enlace o al cerrar la aplicación.",
            Theme.Font(8.25f), Theme.Muted);
        _powerLinkToggle = new ToggleSwitch { BackColor = Theme.Card };
        _powerLinkToggle.CheckedChanged += (_, _) =>
        {
            if (_syncing) return;
            _host.SetPowerModeLinkEnabled(_powerLinkToggle.Checked);
            UpdatePowerText();
        };
        _powerCard.Controls.AddRange(new Control[]
        {
            _powerTitle, _powerHint, _powerMapping, _powerCurrent, _powerStatus, _powerLinkToggle
        });

        _logCard = new CardPanel { BackColor = Theme.Card };
        _logTitle = CardLabel("REGISTRO TÉRMICO CONTINUO", Theme.Font(10.5f, FontStyle.Bold), Theme.Text);
        _logHint = CardLabel(
            "Escribe una fila cada 2 segundos (CPU, GPU, RPM, perfil, salida, guardián, alimentación y carga) en un CSV " +
            "diario. Sigue funcionando con la ventana oculta en la bandeja.",
            Theme.Font(8.25f), Theme.Muted);
        _logStatus = CardLabel("Registro desactivado", Theme.Font(11f, FontStyle.Bold), Theme.Muted);
        _logSamples = CardLabel("0 muestras en esta sesión", Theme.Font(9.25f), Theme.Text);
        _logSummary = CardLabel(
            "Las estadísticas de CPU, GPU y RPM aparecerán cuando haya muestras.",
            Theme.Font(8.5f), Theme.Muted);
        _logPath = CardLabel("Archivo: —", Theme.Font(8.25f), Theme.Muted);
        _logError = CardLabel(string.Empty, Theme.Font(8.25f), Theme.Amber);
        _logToggle = new ToggleSwitch { BackColor = Theme.Card };
        _logToggle.CheckedChanged += (_, _) =>
        {
            if (_syncing) return;
            _host.SetThermalLoggingEnabled(_logToggle.Checked);
            RefreshLogging();
        };
        _exportButton = MakeButton("Exportar registro de hoy…", ButtonKind.Secondary, 200);
        _exportButton.Click += async (_, _) => await ExportLogAsync();
        _folderButton = MakeButton("Abrir carpeta", ButtonKind.Secondary, 130);
        _folderButton.Click += (_, _) => _host.OpenThermalLogFolder();
        _logCard.Controls.AddRange(new Control[]
        {
            _logTitle, _logHint, _logStatus, _logSamples, _logSummary, _logPath, _logError,
            _logToggle, _exportButton, _folderButton
        });

        _updateCard = new CardPanel { BackColor = Theme.Card };
        _updateTitle = CardLabel("ACTUALIZACIONES", Theme.Font(10.5f, FontStyle.Bold), Theme.Text);
        _updateAutoLabel = CardLabel("Automática", Theme.Font(8f), Theme.Muted);
        _updateAutoToggle = new ToggleSwitch { BackColor = Theme.Card };
        _updateAutoToggle.CheckedChanged += (_, _) =>
        {
            if (_syncing) return;
            _host.SetAutoUpdateCheckEnabled(_updateAutoToggle.Checked);
            RefreshUpdates();
        };
        _updateVersion = CardLabel("Versión instalada: —", Theme.Font(8.4f), Theme.Muted);
        _updateStatus = CardLabel("Sin comprobar", Theme.Font(11f, FontStyle.Bold), Theme.Text);
        _updateDetail = CardLabel(
            "Pulsa Buscar actualizaciones para consultar la última release estable.",
            Theme.Font(8.25f), Theme.Muted);
        _updateProgress = new ThemedProgressBar
        {
            BackColor = Theme.Card,
            AccentColor = Theme.Accent,
            Visible = false
        };
        _updateLast = CardLabel("Última comprobación: nunca.", Theme.Font(7.9f), Theme.Faint);
        _updateCheckButton = MakeButton("Buscar actualizaciones", ButtonKind.Secondary, 170);
        _updateCheckButton.Font = Theme.Font(8.4f, FontStyle.Bold);
        _updateCheckButton.Click += async (_, _) => await CheckForUpdatesAsync();
        _updateActionButton = MakeButton("Ver release", ButtonKind.Primary, 170);
        _updateActionButton.Font = Theme.Font(8.4f, FontStyle.Bold);
        _updateActionButton.Click += async (_, _) => await RunUpdateActionAsync();
        _updateCard.Controls.AddRange(new Control[]
        {
            _updateTitle, _updateAutoLabel, _updateAutoToggle, _updateVersion, _updateStatus,
            _updateDetail, _updateProgress, _updateLast, _updateCheckButton, _updateActionButton
        });

        Controls.AddRange(new Control[] { _interfaceCard, _powerCard, _logCard, _updateCard });
        _refreshTimer = new System.Windows.Forms.Timer { Interval = 1000 };
        _refreshTimer.Tick += (_, _) => RefreshLive();
        _refreshTimer.Start();
        UpdateState(host.Controller.State);
        RefreshStartWithWindowsStatus();
        RefreshLive();
        RefreshUpdates();
    }

    private static Label CardLabel(string text, Font font, Color color) => new()
    {
        Text = text,
        Font = font,
        ForeColor = color,
        BackColor = Theme.Card,
        AutoEllipsis = true
    };

    private static ThemedButton MakeButton(string text, ButtonKind kind, int width) => new()
    {
        Text = text,
        Kind = kind,
        Font = Theme.Font(8.75f, FontStyle.Bold),
        CornerRadius = 9,
        SurfaceColor = Theme.Card,
        Width = width
    };

    public void OnActivated()
    {
        RefreshStartWithWindowsStatus();
        RefreshLive();
        RefreshUpdates();
    }

    public void UpdateState(ThermalState state)
    {
        if (IsDisposed) return;
        _syncing = true;
        _hudToggle.Checked = _host.IsHudVisible;
        _logToggle.Checked = _host.Controller.SnapshotSettings().ThermalLoggingEnabled;
        _powerLinkToggle.Checked = _host.Controller.SnapshotSettings().PowerModeLinkEnabled;
        _syncing = false;
        UpdateHudText();
        UpdatePowerText();
        RefreshLogging();
    }

    private void UpdateHudText()
    {
        _hudHint.ForeColor = _hudToggle.Checked ? Theme.Text : Theme.Muted;
        _hudToggle.Invalidate();
    }

    private void RefreshLive()
    {
        if (IsDisposed) return;
        var visible = _host.IsHudVisible;
        if (_hudToggle.Checked != visible)
        {
            _syncing = true;
            _hudToggle.Checked = visible;
            _syncing = false;
            UpdateHudText();
        }
        RefreshLogging();
        var settings = _host.Controller.SnapshotSettings();
        if (_logToggle.Checked != settings.ThermalLoggingEnabled)
        {
            _syncing = true;
            _logToggle.Checked = settings.ThermalLoggingEnabled;
            _syncing = false;
        }
        if (_powerLinkToggle.Checked != settings.PowerModeLinkEnabled)
        {
            _syncing = true;
            _powerLinkToggle.Checked = settings.PowerModeLinkEnabled;
            _syncing = false;
        }
        UpdatePowerText();
        RefreshUpdates();
    }

    private void RefreshLogging()
    {
        if (IsDisposed) return;
        var stats = _host.ThermalLogger.GetStats();
        _logStatus.Text = stats.Enabled ? "Registro activo · una fila cada 2 s" : "Registro desactivado";
        _logStatus.ForeColor = stats.Enabled ? Theme.Green : Theme.Muted;
        _logSamples.Text = $"{stats.SampleCount} muestras en esta sesión";
        _logPath.Text = stats.CurrentPath is null
            ? $"Archivo: aún no se ha creado (carpeta: {_host.ThermalLogger.DirectoryPath})"
            : "Archivo: " + stats.CurrentPath;
        if (!string.IsNullOrWhiteSpace(stats.LastError))
        {
            _logError.Text = "Último error de escritura: " + stats.LastError;
            _logError.ForeColor = Theme.Amber;
        }
        else
        {
            _logError.Text = string.Empty;
        }
        if (stats.SampleCount > 0)
        {
            _logSummary.Text =
                $"CPU media {Format(stats.AverageCpuC)} °C · máx {Format(stats.PeakCpuC)} °C\n" +
                $"GPU media {Format(stats.AverageGpuC)} °C · máx {Format(stats.PeakGpuC)} °C · RPM máx {Format(stats.PeakRpm)}";
            _logSummary.ForeColor = Theme.Text;
        }
        else
        {
            _logSummary.Text = "Las estadísticas de CPU, GPU y RPM aparecerán cuando haya muestras.";
            _logSummary.ForeColor = Theme.Muted;
        }
        if (_logToggle.Checked != stats.Enabled)
        {
            _syncing = true;
            _logToggle.Checked = stats.Enabled;
            _syncing = false;
        }
        _logToggle.Invalidate();
    }

    private static string Format(double? value) => value is double v ? $"{v:0.0}" : "—";

    private void UpdatePowerText()
    {
        if (IsDisposed) return;
        var available = _host.IsWindowsPowerModeAvailable;
        _powerLinkToggle.Enabled = available;
        _powerLinkToggle.Invalidate();
        if (!available)
        {
            _powerCurrent.Text = _host.IsDemo
                ? "Modo actual de Windows: no se modifica en modo demo."
                : "Modo actual de Windows: no disponible en esta versión del sistema.";
            _powerCurrent.ForeColor = Theme.Faint;
            _powerStatus.Text = _host.IsDemo
                ? "El enlace de energía solo se aplica en la app real."
                : "La API de modos de energía (overlay) de Windows 10/11 no está disponible.";
            _powerStatus.ForeColor = Theme.Faint;
            return;
        }
        var current = _host.GetCurrentWindowsPowerMode();
        _powerCurrent.Text = "Modo actual de Windows: " + WindowsPowerLink.Label(current);
        _powerCurrent.ForeColor = Theme.Text;
        _powerStatus.Text = "El modo original de Windows se restaura al desactivar el enlace o al cerrar la aplicación.";
        _powerStatus.ForeColor = Theme.Muted;
    }

    private void RefreshStartWithWindowsStatus()
    {
        if (IsDisposed) return;
        var status = _host.GetStartWithWindowsStatus();
        _syncing = true;
        _startToggle.Checked = status.Enabled;
        _syncing = false;
        _startToggle.Enabled = !_startBusy && status.Supported;
        _startToggle.Invalidate();
        _startStatus.Text = _host.IsDemo
            ? "Modo demo: no se crea ninguna tarea programada."
            : status.Detail;
        _startStatus.ForeColor = !status.Supported ? Theme.Amber :
            status.Enabled ? Theme.Green : Theme.Muted;
    }

    private async Task OnStartWithWindowsChangedAsync()
    {
        if (_syncing || _startBusy) return;
        _startBusy = true;
        _startToggle.Enabled = false;
        var want = _startToggle.Checked;
        var ok = await _host.SetStartWithWindowsAsync(want);
        _startBusy = false;
        if (ok)
        {
            RefreshStartWithWindowsStatus();
        }
        else
        {
            RefreshStartWithWindowsStatus();
        }
    }

    private async Task ExportLogAsync()
    {
        using var dialog = new SaveFileDialog
        {
            Title = "Exportar registro térmico",
            Filter = "Valores separados por punto y coma (*.csv)|*.csv",
            FileName = $"RegistroTermico-AORUS15G-{DateTime.Now:yyyyMMdd}.csv",
            OverwritePrompt = true
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            var path = dialog.FileName;
            var ok = await Task.Run(() =>
            {
                var copied = _host.ExportThermalLog(path, out var error);
                return (copied, error);
            });
            if (ok.copied)
                _host.ShowToast("Registro térmico exportado: " + path, LogLevel.Success);
            else
                _host.ShowToast("No se pudo exportar el registro: " + ok.error, LogLevel.Error);
        }
        catch (Exception ex)
        {
            _host.ShowToast("No se pudo exportar el registro: " + ex.Message, LogLevel.Error);
        }
    }

    private async Task CheckForUpdatesAsync()
    {
        if (_updateActionBusy) return;
        await _host.CheckForUpdatesAsync(manual: true);
        if (!IsDisposed) RefreshUpdates();
    }

    private async Task RunUpdateActionAsync()
    {
        if (_updateActionBusy) return;
        var status = _host.GetUpdateStatus();
        if (status.IsBusy) return;
        _updateActionBusy = true;
        try
        {
            if (status.Phase == UpdatePhase.Available && status.IsInstalledCopy)
                await _host.DownloadUpdateAsync();
            else if (status.Phase == UpdatePhase.ReadyToInstall)
                await _host.InstallUpdateAsync();
            else
                _host.OpenUpdateReleasePage();
        }
        catch (Exception ex)
        {
            _host.ShowToast("No se pudo continuar con la actualización: " + ex.Message, LogLevel.Error);
        }
        finally
        {
            _updateActionBusy = false;
            if (!IsDisposed) RefreshUpdates();
        }
    }

    public void RefreshUpdates()
    {
        if (IsDisposed || _updateStatus is null || _updateActionButton is null) return;
        var status = _host.GetUpdateStatus();
        var settings = _host.Controller.SnapshotSettings();
        if (_updateAutoToggle.Checked != settings.AutoUpdateCheckEnabled)
        {
            _syncing = true;
            _updateAutoToggle.Checked = settings.AutoUpdateCheckEnabled;
            _syncing = false;
        }
        _updateAutoToggle.Enabled = !_host.IsDemo && !status.IsBusy && !_updateActionBusy;
        _updateAutoToggle.Invalidate();
        _updateVersion.Text = $"Versión instalada v{status.CurrentVersionText} · canal estable";
        _updateStatus.Text = status.Headline;
        _updateStatus.ForeColor = status.Phase switch
        {
            UpdatePhase.UpToDate => Theme.Green,
            UpdatePhase.Available or UpdatePhase.ReadyToInstall => Theme.Accent,
            UpdatePhase.Checking or UpdatePhase.Downloading or UpdatePhase.Installing => Theme.Accent,
            UpdatePhase.Error => Theme.Amber,
            _ => Theme.Muted
        };
        _updateDetail.Text = status.Detail;
        _updateDetail.ForeColor = status.Phase == UpdatePhase.Error || status.Error is not null
            ? Theme.Amber
            : Theme.Muted;
        _updateProgress.Visible = status.Phase == UpdatePhase.Downloading && status.Progress is not null;
        if (status.Progress is double progress) _updateProgress.Value = progress;
        _updateLast.Text = settings.LastUpdateCheckUtc is DateTime last
            ? "Última comprobación: " + last.ToLocalTime().ToString("dd/MM/yyyy HH:mm") + "."
            : "Última comprobación: nunca.";
        _updateCheckButton.Enabled = !_host.IsDemo && !status.IsBusy && !_updateActionBusy;

        string actionText;
        ButtonKind actionKind;
        var actionEnabled = !status.IsBusy && !_updateActionBusy;
        switch (status.Phase)
        {
            case UpdatePhase.Available when status.IsInstalledCopy:
                actionText = "Descargar";
                actionKind = ButtonKind.Primary;
                break;
            case UpdatePhase.Available:
                actionText = "Ver release";
                actionKind = ButtonKind.Primary;
                break;
            case UpdatePhase.ReadyToInstall:
                actionText = "Instalar y reiniciar";
                actionKind = ButtonKind.Primary;
                actionEnabled = actionEnabled && status.IsInstalledCopy;
                break;
            case UpdatePhase.Downloading:
                actionText = "Descargando…";
                actionKind = ButtonKind.Secondary;
                actionEnabled = false;
                break;
            case UpdatePhase.Checking:
                actionText = "Comprobando…";
                actionKind = ButtonKind.Secondary;
                actionEnabled = false;
                break;
            case UpdatePhase.Installing:
                actionText = "Instalando…";
                actionKind = ButtonKind.Secondary;
                actionEnabled = false;
                break;
            default:
                actionText = "Ver release";
                actionKind = ButtonKind.Secondary;
                break;
        }
        _updateActionButton.Text = actionText;
        _updateActionButton.Kind = actionKind;
        _updateActionButton.Enabled = actionEnabled;
        _updateActionButton.Invalidate();
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (Width < 500 || Height < 400) return;
        const int gap = 14;
        const int interfaceHeight = 218;
        var w = Width;
        var leftWidth = Math.Clamp((int)(w * 0.56), 430, w - 330);
        var rightWidth = Math.Max(310, w - leftWidth - gap);
        _interfaceCard.SetBounds(0, 0, leftWidth, interfaceHeight);
        _powerCard.SetBounds(0, interfaceHeight + gap, leftWidth, Math.Max(180, Height - interfaceHeight - gap));
        var logHeight = Math.Max(352, Height - 274);
        _logCard.SetBounds(leftWidth + gap, 0, rightWidth, logHeight);
        var updateTop = logHeight + gap;
        var updateHeight = Math.Max(228, Height - updateTop);
        _updateCard.SetBounds(leftWidth + gap, updateTop, rightWidth, updateHeight);

        _interfaceTitle.SetBounds(20, 14, leftWidth - 40, 24);
        _hudLabel.SetBounds(20, 48, leftWidth - 100, 24);
        _hudToggle.SetBounds(leftWidth - 72, 43, 52, 28);
        _hudHint.SetBounds(20, 74, leftWidth - 40, 34);
        _interfaceSeparator.SetBounds(20, 112, leftWidth - 40, 1);
        _startLabel.SetBounds(20, 124, leftWidth - 100, 24);
        _startToggle.SetBounds(leftWidth - 72, 119, 52, 28);
        _startHint.SetBounds(20, 150, leftWidth - 40, 34);
        _startStatus.SetBounds(20, 186, leftWidth - 40, 20);

        _powerTitle.SetBounds(20, 14, leftWidth - 100, 24);
        _powerLinkToggle.SetBounds(leftWidth - 72, 9, 52, 28);
        _powerHint.SetBounds(20, 44, leftWidth - 40, 48);
        _powerMapping.SetBounds(20, 104, leftWidth - 40, 62);
        _powerCurrent.SetBounds(20, 178, leftWidth - 40, 24);
        _powerStatus.SetBounds(20, 208, leftWidth - 40, 46);

        _logTitle.SetBounds(20, 14, rightWidth - 100, 24);
        _logToggle.SetBounds(rightWidth - 72, 9, 52, 28);
        _logHint.SetBounds(20, 44, rightWidth - 40, 42);
        _logStatus.SetBounds(20, 94, rightWidth - 40, 24);
        _logSamples.SetBounds(20, 124, rightWidth - 40, 22);
        _logSummary.SetBounds(20, 152, rightWidth - 40, 50);
        _logPath.SetBounds(20, 208, rightWidth - 40, 52);
        _logError.SetBounds(20, 262, rightWidth - 40, 22);
        var buttonY = Math.Max(300, _logCard.Height - 54);
        var half = (rightWidth - 40 - 10) / 2;
        _exportButton.SetBounds(20, buttonY, half, 38);
        _folderButton.SetBounds(30 + half, buttonY, half, 38);

        _updateTitle.SetBounds(20, 14, rightWidth - 180, 24);
        _updateAutoLabel.SetBounds(rightWidth - 154, 13, 76, 20);
        _updateAutoToggle.SetBounds(rightWidth - 72, 9, 52, 28);
        _updateVersion.SetBounds(20, 42, rightWidth - 40, 18);
        _updateStatus.SetBounds(20, 62, rightWidth - 40, 24);
        _updateDetail.SetBounds(20, 88, rightWidth - 40, 34);
        _updateProgress.SetBounds(20, 126, rightWidth - 40, 8);
        _updateLast.SetBounds(20, 140, rightWidth - 40, 18);
        var updateButtonWidth = (rightWidth - 40 - 10) / 2;
        var updateButtonY = _updateCard.Height - 48;
        _updateCheckButton.SetBounds(20, updateButtonY, updateButtonWidth, 34);
        _updateActionButton.SetBounds(30 + updateButtonWidth, updateButtonY, updateButtonWidth, 34);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _refreshTimer?.Stop();
            _refreshTimer?.Dispose();
        }
        base.Dispose(disposing);
    }
}
