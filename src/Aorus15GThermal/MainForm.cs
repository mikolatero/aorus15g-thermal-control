using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using Aorus15GThermal.Core;
using Aorus15GThermal.UI;
using Aorus15GThermal.Views;

namespace Aorus15GThermal;

public sealed class MainForm : Form
{
    private const int SidebarWidth = 222;
    private const int HeaderHeight = 78;
    private const int DiagnosticsPage = 6;
    private const int ThermalTestPage = 5;
    private const int AutomationPage = 4;
    private const int CalibrationPage = 3;
    private const int SystemPage = 7;
    private const int QuickSettingsPage = 8;
    private static readonly string[] PageTitles =
    {
        "Resumen térmico",
        "Control de ventiladores",
        "Mi curva",
        "Calibrar curva",
        "Automatización",
        "Test térmico",
        "Diagnóstico",
        "Sistema",
        "Brillo y sonido"
    };

    private static readonly string[] PageSubtitles =
    {
        "Temperaturas, ventiladores y estado del firmware en tiempo real.",
        "Perfiles del firmware Gigabyte. Los cambios se aplican al instante.",
        "Define temperatura → velocidad con protección térmica automática.",
        "Benchmark por fases para encontrar la curva que mantiene tu objetivo usando CPU y GPU.",
        "Perfiles por energía o juego, bandeja del sistema y temporizador.",
        "Test de salud térmica con detección de limitación y exportación CSV.",
        "Estado de WMI, sensores, registro y herramientas de soporte.",
        "HUD, inicio con Windows, energía, registro térmico y actualizaciones.",
        "Brillo de pantalla, volumen, silencio e indicadores OSD."
    };

    private readonly ThermalController _controller;
    private readonly SettingsStore _settingsStore;
    private readonly FileLog _fileLog;
    private readonly bool _demo;
    private readonly Icon? _appIcon;
    private readonly Image? _logoImage;
    private readonly PictureBox _logo;
    private readonly Label _brandModel;
    private readonly Label _brandSub;
    private readonly Label _brandTag;
    private readonly NavButton[] _nav;
    private readonly CardPanel _sideCard;
    private readonly Label _versionLabel;
    private readonly Label _demoLabel;
    private readonly Label _pageTitle;
    private readonly Label _pageSubtitle;
    private readonly PillLabel _wmiPill;
    private readonly PillLabel _modePill;
    private readonly PillLabel _outputPill;
    private readonly ThemedButton _normalButton;
    private readonly ToastControl _toast;
    private readonly System.Windows.Forms.Timer _toastTimer;
    private readonly ToolTip _tips;
    private readonly DashboardView _dashboard;
    private readonly FansView _fans;
    private readonly CurveView _curve;
    private readonly CurveCalibrationView _curveCalibrationView;
    private readonly AutomationView _automation;
    private readonly ThermalTestView _thermalTestView;
    private readonly DiagnosticsView _diagnostics;
    private readonly SystemView _systemView;
    private readonly UpdateManager _updates;
    private readonly System.Windows.Forms.Timer _updateTimer;
    private readonly DisplayBrightnessService _brightness;
    private readonly AudioVolumeService _volume;
    private readonly OsdForm _osd;
    private readonly SemaphoreSlim _brightnessGate = new(1, 1);
    private readonly QuickSettingsView _quickSettingsView;
    private readonly ThermalSessionLogger _thermalLogger;
    private readonly WindowsPowerModeController _powerMode = new();
    private readonly Control[] _pages;
    private readonly FnF1Hotkey _fnF1Hotkey = new();
    private readonly ThermalLoadGenerator _thermalLoad = new();
    private readonly ThermalLoadGenerator _calibrationLoad = new();
    private NotifyIcon? _trayIcon;
    private ContextMenuStrip? _trayMenu;
    private ToolStripMenuItem? _trayStatus;
    private ToolStripMenuItem? _trayOpen;
    private ToolStripMenuItem? _trayExit;
    private readonly Dictionary<FanMode, ToolStripMenuItem> _trayModeItems = new();
    private readonly Dictionary<int, ToolStripMenuItem> _trayMaxItems = new();
    private ToolStripMenuItem? _trayMaxHold;
    private ToolStripMenuItem? _trayCancelMax;
    private ToolStripMenuItem? _trayHud;
    private ToolStripMenuItem? _trayQuickSettings;
    private HudForm? _hud;
    private bool _startInTray;
    private bool _powerLinkApplied;
    private FanMode? _lastLinkedFanMode;
    private bool _powerModeErrorShown;
    private Task? _startTask;
    private long _lastHotkeyTick = -10000;
    private long _lastBrightnessKeyTick = -10000;
    private long _lastBrightnessSetTick = -10000;
    private bool _started;
    private bool _closing;
    private bool _allowClose;
    private bool _forceExit;
    private bool _sessionEnding;
    private bool _busy;
    private bool _brightnessAvailable;
    private bool _volumeAvailable;
    private bool _volumeMuted;
    private int _brightnessPercent;
    private int _volumePercent;
    private int _currentPage;

    public ThermalController Controller => _controller;
    public SettingsStore SettingsStore => _settingsStore;
    public FileLog FileLog => _fileLog;
    public bool IsDemo => _demo;
    public bool IsBusy => _busy;
    public bool HotkeysRegistered => _fnF1Hotkey.IsRegistered;
    public string HotkeyStatus => _fnF1Hotkey.Status;
    public WindowsSensorFeed? WindowsFeed { get; }
    public bool IsHudVisible => _hud is { Visible: true };
    public ThermalSessionLogger ThermalLogger => _thermalLogger;
    public HudForm? HudWindow => _hud;
    public OsdForm OsdWindow => _osd;
    public bool IsWindowsPowerModeAvailable => !_demo && _powerMode.IsAvailable;
    public UpdateStatus GetUpdateStatus() => _updates.Status;
    public bool IsBrightnessAvailable => !_demo && _brightnessAvailable;
    public int BrightnessPercent => _brightnessPercent;
    public string BrightnessSourceDescription => _brightness.SourceDescription;
    public bool IsVolumeAvailable => !_demo && _volumeAvailable;
    public int VolumePercent => _volumePercent;
    public bool IsVolumeMuted => _volumeMuted;

    public MainForm(
        ThermalController controller,
        SettingsStore settingsStore,
        FileLog fileLog,
        bool demo,
        WindowsSensorFeed? windowsFeed,
        bool startInTray = false,
        UpdateManager? updates = null)
    {
        _controller = controller;
        _settingsStore = settingsStore;
        _fileLog = fileLog;
        _demo = demo;
        _startInTray = startInTray;
        _updates = updates ?? new UpdateManager(_fileLog, _demo);
        _brightness = new DisplayBrightnessService();
        _volume = new AudioVolumeService();
        _osd = new OsdForm();
        _volume.VolumeChanged += OnVolumeChanged;
        _updateTimer = new System.Windows.Forms.Timer { Interval = (int)TimeSpan.FromHours(1).TotalMilliseconds };
        _updateTimer.Tick += async (_, _) => await MaybeAutoCheckForUpdatesAsync();
        WindowsFeed = windowsFeed;
        _thermalLogger = new ThermalSessionLogger(_settingsStore.LogDirectory);
        _thermalLogger.Enabled = _controller.SnapshotSettings().ThermalLoggingEnabled;

        Text = "AORUS 15G · Thermal Control";
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        Font = Theme.Font(9.5f);
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1340, 860);
        MinimumSize = new Size(1180, 740);
        AutoScaleMode = AutoScaleMode.None;
        DoubleBuffered = true;
        KeyPreview = true;
        if (startInTray)
        {
            ShowInTaskbar = false;
            Opacity = 0;
        }
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        try
        {
            using var iconStream = Assembly.GetExecutingAssembly()
                .GetManifestResourceStream("Aorus15GThermal.Assets.app.ico");
            if (iconStream is not null) _appIcon = new Icon(iconStream);
            _appIcon ??= Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            if (_appIcon is not null) Icon = _appIcon;
        }
        catch
        {
        }

        _tips = new ToolTip { AutoPopDelay = 9000, InitialDelay = 350, ReshowDelay = 100 };

        _logo = new PictureBox
        {
            BackColor = Theme.Sidebar,
            SizeMode = PictureBoxSizeMode.Zoom
        };
        try
        {
            using var stream = Assembly.GetExecutingAssembly()
                .GetManifestResourceStream("Aorus15GThermal.Assets.app-icon-256.png");
            if (stream is not null)
            {
                _logoImage = Image.FromStream(stream);
                _logo.Image = _logoImage;
            }
        }
        catch
        {
        }

        _brandModel = SidebarLabel("AORUS 15G", Theme.Font(12.5f, FontStyle.Bold), Theme.Text);
        _brandSub = SidebarLabel("THERMAL CONTROL", Theme.Font(7.5f, FontStyle.Bold), Theme.Accent);
        _brandTag = SidebarLabel("15G YC · WMI ACPI", Theme.Font(7.5f), Theme.Faint);

        var glyphs = new[] { "▦", "✣", "∿", "◎", "⚡", "⏱", "⚙", "▤", "☀" };
        var names = new[] { "Resumen", "Ventiladores", "Mi curva", "Calibrar curva", "Automatizar", "Test térmico", "Diagnóstico", "Sistema", "Brillo y sonido" };
        _nav = new NavButton[glyphs.Length];
        for (var i = 0; i < _nav.Length; i++)
        {
            var index = i;
            _nav[i] = new NavButton { Text = names[i], Glyph = glyphs[i] };
            _nav[i].Click += (_, _) => ShowPage(index);
        }

        _sideCard = new CardPanel
        {
            FillColor = Theme.Card,
            BorderColor = Theme.BorderSoft,
            BackColor = Theme.Card,
            CornerRadius = 14
        };
        var sideTitle = new Label
        {
            Text = "SEGURO POR DISEÑO",
            Font = Theme.Font(7.5f, FontStyle.Bold),
            ForeColor = Theme.Accent,
            BackColor = Theme.Card,
            AutoSize = false
        };
        var sideLines = new[]
        {
            "•  Arranque en perfil Normal",
            "•  Guardián térmico opcional",
            "•  Fn+F1: 100 % temporal",
            "•  Sin servicios residentes"
        };
        _sideCard.Controls.Add(sideTitle);
        var lineLabels = new List<Label>();
        foreach (var line in sideLines)
        {
            var label = new Label
            {
                Text = line,
                Font = Theme.Font(8.25f),
                ForeColor = Theme.Text,
                BackColor = Theme.Card,
                AutoSize = false,
                AutoEllipsis = true
            };
            lineLabels.Add(label);
            _sideCard.Controls.Add(label);
        }
        sideTitle.SetBounds(14, 12, 166, 18);
        lineLabels[0].SetBounds(14, 37, 168, 19);
        lineLabels[1].SetBounds(14, 56, 168, 19);
        lineLabels[2].SetBounds(14, 75, 168, 19);
        lineLabels[3].SetBounds(14, 94, 168, 19);

        _versionLabel = SidebarLabel(
            $"v{UpdateProtocol.VersionText(_updates.CurrentVersion)} · WMI ACPI",
            Theme.Font(8f),
            Theme.Faint);
        _demoLabel = SidebarLabel(_demo ? "MODO SIMULACIÓN" : string.Empty, Theme.Font(8f, FontStyle.Bold), Theme.Amber);

        _pageTitle = new Label
        {
            Text = PageTitles[0],
            Font = Theme.Font(18.5f, FontStyle.Bold),
            ForeColor = Theme.Text,
            BackColor = Theme.Bg,
            AutoSize = false,
            AutoEllipsis = true
        };
        _pageSubtitle = new Label
        {
            Text = PageSubtitles[0],
            Font = Theme.Font(9f),
            ForeColor = Theme.Muted,
            BackColor = Theme.Bg,
            AutoSize = false,
            AutoEllipsis = true
        };
        _wmiPill = new PillLabel { BackColor = Theme.Bg };
        _modePill = new PillLabel { BackColor = Theme.Bg };
        _outputPill = new PillLabel { BackColor = Theme.Bg };
        _normalButton = new ThemedButton
        {
            Text = "Normal",
            Kind = ButtonKind.Amber,
            Font = Theme.Font(9.5f, FontStyle.Bold),
            CornerRadius = 10,
            SurfaceColor = Theme.Bg
        };
        _normalButton.Click += async (_, _) => await ApplyFanModeAsync(FanMode.Normal);
        _tips.SetToolTip(_normalButton, "Restaura el perfil Normal del firmware (salida automática).");

        _toast = new ToastControl();
        _toastTimer = new System.Windows.Forms.Timer { Interval = 4500 };
        _toastTimer.Tick += (_, _) =>
        {
            _toastTimer.Stop();
            _toast.Visible = false;
        };

        _dashboard = new DashboardView(this);
        _fans = new FansView(this);
        _curve = new CurveView(this);
        _curveCalibrationView = new CurveCalibrationView(this);
        _automation = new AutomationView(this);
        _thermalTestView = new ThermalTestView(this);
        _diagnostics = new DiagnosticsView(this);
        _systemView = new SystemView(this);
        _quickSettingsView = new QuickSettingsView(this);
        _pages = new Control[]
        {
            _dashboard, _fans, _curve, _curveCalibrationView, _automation, _thermalTestView, _diagnostics,
            _systemView, _quickSettingsView
        };
        InitializeTray();

        Controls.Add(_logo);
        Controls.Add(_brandModel);
        Controls.Add(_brandSub);
        Controls.Add(_brandTag);
        Controls.AddRange(_nav);
        Controls.Add(_sideCard);
        Controls.Add(_versionLabel);
        Controls.Add(_demoLabel);
        Controls.Add(_pageTitle);
        Controls.Add(_pageSubtitle);
        Controls.Add(_wmiPill);
        Controls.Add(_modePill);
        Controls.Add(_outputPill);
        Controls.Add(_normalButton);
        Controls.AddRange(_pages);
        Controls.Add(_toast);

        _controller.Tick += OnControllerTick;
        _controller.StateChanged += OnControllerStateChanged;
        _controller.TemporaryMaxExpired += OnTemporaryMaxExpired;
        _controller.CurveCalibrationUpdated += OnCurveCalibrationUpdated;
        _updates.StatusChanged += OnUpdateStatusChanged;

        _wmiPill.Text = _demo ? "SIMULACIÓN" : "Iniciando…";
        SetPill(_wmiPill, _wmiPill.Text, _demo ? Theme.Amber : Theme.Muted);
        SetPill(_modePill, "Normal", Theme.Accent);
        SetPill(_outputPill, "Salida —", Theme.Faint);
        ShowPage(0);
        LayoutHeader();
        _dashboard.UpdateState(_controller.State);
        _fans.UpdateState(_controller.State);
        _curve.UpdateState(_controller.State);
    }

    private static Label SidebarLabel(string text, Font font, Color color) => new()
    {
        Text = text,
        Font = font,
        ForeColor = color,
        BackColor = Theme.Sidebar,
        AutoSize = false,
        AutoEllipsis = true
    };

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        try
        {
            var enabled = 1;
            if (DwmSetWindowAttribute(Handle, 20, ref enabled, sizeof(int)) != 0)
                DwmSetWindowAttribute(Handle, 19, ref enabled, sizeof(int));
        }
        catch
        {
        }
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        var area = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1366, 728);
        var width = Math.Min(1340, Math.Max(1000, area.Width - 40));
        var height = Math.Min(860, Math.Max(660, area.Height - 40));
        MinimumSize = new Size(Math.Min(1180, Math.Max(900, area.Width - 20)),
            Math.Min(740, Math.Max(640, area.Height - 20)));
        Size = new Size(width, height);
        Location = new Point(area.Left + (area.Width - width) / 2, area.Top + (area.Height - height) / 2);
    }

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        if (_started) return;
        _started = true;
        _fnF1Hotkey.Register(Handle);
        _fileLog.Write(_fnF1Hotkey.IsRegistered ? "INFO" : "WARN", _fnF1Hotkey.Status);
        _startTask = Task.Run(() => _controller.Start());
        if (_startInTray)
        {
            _startInTray = false;
            Opacity = 1;
            Hide();
            ShowInTaskbar = false;
            _fileLog.Write("INFO", "Inicio en la bandeja (--tray).");
        }
        try
        {
            await _startTask;
        }
        catch (Exception ex)
        {
            _fileLog.Write("ERROR", "Inicio del controlador: " + ex.Message);
            ShowToast("No se pudo iniciar el controlador térmico: " + ex.Message, LogLevel.Error);
        }
        if (!IsDisposed)
        {
            UpdateAllFromState(_controller.State);
            if (_controller.SnapshotSettings().ShowHud) SetHudEnabled(true, persist: false);
            ApplyWindowsPowerLink(_controller.State, force: true);
            await RefreshQuickSettingsAsync();
            _updateTimer.Start();
            _ = MaybeAutoCheckForUpdatesAsync();
        }
    }

    public void ShowPage(int index)
    {
        if (index < 0 || index >= _pages.Length) return;
        _currentPage = index;
        for (var i = 0; i < _pages.Length; i++)
        {
            _pages[i].Visible = i == index;
            _nav[i].Selected = i == index;
            _nav[i].Invalidate();
        }
        _pageTitle.Text = PageTitles[index];
        _pageSubtitle.Text = PageSubtitles[index];
        if (index == DiagnosticsPage) _diagnostics.OnActivated();
        if (index == SystemPage) _systemView.OnActivated();
        if (index == QuickSettingsPage) _quickSettingsView.OnActivated();
        PerformLayout();
    }

    public async Task<bool> ApplyFanModeAsync(FanMode mode, int? percent = null)
    {
        if (_closing || _busy) return false;
        _busy = true;
        Cursor = Cursors.AppStarting;
        bool ok;
        try
        {
            if (mode == FanMode.Normal && _controller.IsCurveCalibrationActive)
            {
                _calibrationLoad.Stop();
                try { await Task.Run(() => _controller.StopCurveCalibration()); } catch { }
            }
            ok = await Task.Run(() => _controller.RequestMode(mode, percent));
            PersistSettings();
            if (ok)
            {
                var message = mode switch
                {
                    FanMode.Normal => "Perfil Normal restaurado. Ventiladores de nuevo en automático.",
                    FanMode.Quiet => "Perfil Silencioso aplicado.",
                    FanMode.Gaming => "Perfil Gaming aplicado.",
                    FanMode.Turbo => "Perfil Turbo aplicado: ventiladores al 100 %.",
                    FanMode.Fixed => $"Velocidad manual aplicada: {FanMath.ClampPercent(percent ?? _controller.SnapshotSettings().FixedPercent)} %.",
                    FanMode.CappedAuto => $"Techo automático aplicado: {FanMath.ClampPercent(percent ?? _controller.SnapshotSettings().CappedAutoPercent)} %.",
                    FanMode.Curve => "Mi curva está activa y ya gobierna los ventiladores.",
                    _ => "Perfil aplicado."
                };
                ShowToast(message, LogLevel.Success);
            }
            else
            {
                ShowToast(_controller.State.LastMessage, LogLevel.Error);
            }
        }
        catch (Exception ex)
        {
            ok = false;
            _fileLog.Write("ERROR", "Aplicar perfil: " + ex.Message);
            ShowToast("Error al aplicar el perfil: " + ex.Message, LogLevel.Error);
        }
        finally
        {
            _busy = false;
            Cursor = Cursors.Default;
        }
        if (!IsDisposed)
        {
            UpdateAllFromState(_controller.State);
            if (_currentPage == DiagnosticsPage) _diagnostics.OnActivated();
        }
        return ok;
    }

    public bool PersistSettings()
    {
        var snapshot = _controller.SnapshotSettings();
        if (_settingsStore.Save(snapshot, out var error)) return true;
        _fileLog.Write("WARN", "No se pudo guardar la configuración: " + error);
        ShowToast("No se pudo guardar la configuración: " + error, LogLevel.Warning);
        return false;
    }

    public void ShowToast(string message, LogLevel level)
    {
        if (IsDisposed || string.IsNullOrWhiteSpace(message)) return;
        if (InvokeRequired)
        {
            try { BeginInvoke(new Action(() => ShowToast(message, level))); } catch { }
            return;
        }
        _toast.Message = message;
        _toast.Level = level;
        _toast.Visible = true;
        _toast.BringToFront();
        _toast.Invalidate();
        _toastTimer.Stop();
        _toastTimer.Interval = level == LogLevel.Error ? 8500 : level == LogLevel.Warning ? 6500 : 4500;
        _toastTimer.Start();
        if (!Visible && _trayIcon is not null && _trayIcon.Visible)
        {
            var text = message.Length > 240 ? message[..237] + "…" : message;
            var icon = level switch
            {
                LogLevel.Error => ToolTipIcon.Error,
                LogLevel.Warning => ToolTipIcon.Warning,
                LogLevel.Info => ToolTipIcon.Info,
                _ => ToolTipIcon.None
            };
            _trayIcon.ShowBalloonTip(4000, "AORUS 15G · Thermal Control", text, icon);
        }
    }

    public async Task CheckForUpdatesAsync(bool manual)
    {
        if (_closing || _demo) return;
        if (_updates.IsBusy)
        {
            if (manual)
                ShowToast("Ya hay una operación de actualización en curso.", LogLevel.Info);
            return;
        }
        try
        {
            var result = await _updates.CheckAsync();
            if (!result.Attempted) return;

            _controller.UpdateLastUpdateCheckUtc(DateTime.UtcNow);
            PersistSettings();
            if (!IsDisposed) _systemView.RefreshUpdates();

            var status = result.Status;
            if (status.Phase == UpdatePhase.Available)
            {
                ShowToast(
                    $"Nueva versión v{status.Manifest?.VersionText} disponible. Revísala en Sistema.",
                    LogLevel.Info);
            }
            else if (status.Phase == UpdatePhase.ReadyToInstall)
            {
                ShowToast(
                    $"La actualización v{status.Manifest?.VersionText} ya está descargada y lista para instalar.",
                    LogLevel.Info);
            }
            else if (status.Phase == UpdatePhase.UpToDate && manual)
            {
                ShowToast($"Estás al día · v{status.CurrentVersionText}.", LogLevel.Success);
            }
            else if (status.Phase == UpdatePhase.Error && manual)
            {
                ShowToast(
                    "No se pudo comprobar la actualización: " + (status.Error ?? "error de red."),
                    LogLevel.Warning);
            }
        }
        catch (Exception ex)
        {
            _fileLog.Write("WARN", "Actualizaciones: " + ex.Message);
            if (manual)
                ShowToast("No se pudo comprobar la actualización: " + ex.Message, LogLevel.Warning);
        }
    }

    private async Task MaybeAutoCheckForUpdatesAsync()
    {
        if (_demo || _closing || _updates.IsBusy) return;
        try
        {
            var settings = _controller.SnapshotSettings();
            if (!settings.AutoUpdateCheckEnabled) return;
            var now = DateTime.UtcNow;
            if (settings.LastUpdateCheckUtc is DateTime lastCheck)
            {
                var lastUtc = lastCheck.Kind == DateTimeKind.Utc ? lastCheck : lastCheck.ToUniversalTime();
                if (lastUtc <= now.AddMinutes(5) && now - lastUtc < UpdateProtocol.AutoCheckInterval)
                    return;
            }
            await CheckForUpdatesAsync(manual: false);
        }
        catch (Exception ex)
        {
            _fileLog.Write("WARN", "Actualizaciones: comprobación automática: " + ex.Message);
        }
    }

    public async Task DownloadUpdateAsync()
    {
        if (_demo || _closing || _updates.IsBusy) return;
        var status = _updates.Status;
        if (status.Phase != UpdatePhase.Available || !status.IsInstalledCopy) return;
        try
        {
            var ok = await _updates.DownloadAsync();
            if (ok)
            {
                ShowToast(
                    "Actualización descargada y verificada. Pulsa Instalar y reiniciar.",
                    LogLevel.Success);
            }
            else if (status.Phase == UpdatePhase.Available &&
                     _updates.Status.Error is string error)
            {
                ShowToast("No se pudo descargar la actualización: " + error, LogLevel.Warning);
            }
        }
        catch (Exception ex)
        {
            _fileLog.Write("ERROR", "Actualizaciones: descarga: " + ex.Message);
            ShowToast("No se pudo descargar la actualización: " + ex.Message, LogLevel.Error);
        }
        if (!IsDisposed) _systemView.RefreshUpdates();
    }

    public async Task InstallUpdateAsync()
    {
        if (_demo || _closing || _busy || _updates.IsBusy) return;
        var status = _updates.Status;
        if (status.Phase != UpdatePhase.ReadyToInstall || status.Manifest is null) return;
        if (_controller.IsThermalTestActive || _controller.IsCurveCalibrationActive)
        {
            ShowToast(
                "Detén el test térmico o la calibración antes de instalar una actualización.",
                LogLevel.Warning);
            return;
        }
        if (!status.IsInstalledCopy)
        {
            ShowToast(
                "Esta copia es portátil. Descarga la release y ejecuta el instalador manualmente.",
                LogLevel.Info);
            return;
        }

        var version = status.Manifest.VersionText;
        var choice = MessageBox.Show(
            this,
            $"Se cerrará la aplicación, se instalará la versión {version} y se volverá a abrir automáticamente.\n\n" +
            "Antes de cerrar se restaurará el perfil Normal y el modo de energía original. " +
            "Los ajustes, registros y CSV se conservan.\n\n¿Quieres instalar la actualización ahora?",
            "Instalar actualización",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button2);
        if (choice != DialogResult.Yes) return;

        _busy = true;
        try
        {
            var applicationPath = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(applicationPath))
            {
                _busy = false;
                ShowToast("No se pudo determinar la ruta de la aplicación.", LogLevel.Error);
                return;
            }

            var launch = await _updates.LaunchInstallerAsync(Environment.ProcessId, applicationPath);
            if (!launch.Success)
            {
                _busy = false;
                ShowToast("No se pudo iniciar la actualización: " + launch.Message, LogLevel.Error);
                if (!IsDisposed) _systemView.RefreshUpdates();
                return;
            }

            _fileLog.Write("INFO", $"Actualizaciones: instalando v{version}; cerrando la aplicación.");
            _forceExit = true;
            Close();
        }
        catch (Exception ex)
        {
            _busy = false;
            _fileLog.Write("ERROR", "Actualizaciones: instalación: " + ex.Message);
            ShowToast("No se pudo iniciar la actualización: " + ex.Message, LogLevel.Error);
            if (!IsDisposed) _systemView.RefreshUpdates();
        }
    }

    public void SetAutoUpdateCheckEnabled(bool enabled)
    {
        if (_closing) return;
        _controller.UpdateAutoUpdateCheckEnabled(enabled);
        PersistSettings();
        if (!IsDisposed) _systemView.RefreshUpdates();
        if (enabled && !_demo) _ = MaybeAutoCheckForUpdatesAsync();
    }

    public void OpenUpdateReleasePage()
    {
        var uri = _updates.Status.Manifest?.ReleasePage ?? UpdateProtocol.ReleasesLatestUrl;
        try
        {
            Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            _fileLog.Write("WARN", "No se pudo abrir la página de la release: " + ex.Message);
            ShowToast("No se pudo abrir la página de la release: " + ex.Message, LogLevel.Warning);
        }
    }

    private void OnUpdateStatusChanged(UpdateStatus status)
    {
        if (IsDisposed || !IsHandleCreated) return;
        if (InvokeRequired)
        {
            try { BeginInvoke(new Action<UpdateStatus>(OnUpdateStatusChanged), status); } catch { }
            return;
        }
        if (!IsDisposed) _systemView.RefreshUpdates();
    }

    public async Task RefreshQuickSettingsAsync()
    {
        if (_closing) return;
        if (_demo)
        {
            _brightnessAvailable = false;
            _volumeAvailable = false;
            if (!IsDisposed) _quickSettingsView?.RefreshView();
            return;
        }
        try
        {
            var brightness = await Task.Run(() =>
            {
                var ok = _brightness.TryGetBrightness(out var value);
                return (Ok: ok, Value: value);
            });
            var volumeOk = _volume.TryGetState(out var volumeState);
            if (IsDisposed || _closing) return;
            _brightnessAvailable = brightness.Ok;
            if (brightness.Ok) _brightnessPercent = brightness.Value;
            _volumeAvailable = volumeOk;
            if (volumeOk)
            {
                _volumePercent = volumeState.Percent;
                _volumeMuted = volumeState.Muted;
            }
            _quickSettingsView?.RefreshView();
        }
        catch (Exception ex)
        {
            _fileLog.Write("WARN", "Brillo y volumen: " + ex.Message);
        }
    }

    public async Task SetBrightnessAsync(int percent)
    {
        if (_demo || _closing) return;
        await _brightnessGate.WaitAsync();
        try
        {
            await ApplyBrightnessCoreAsync(QuickControlMath.ClampPercent(percent));
        }
        finally
        {
            _brightnessGate.Release();
        }
    }

    public async Task StepBrightnessAsync(int delta)
    {
        if (_demo || _closing) return;
        await _brightnessGate.WaitAsync();
        try
        {
            if (IsDisposed || _closing) return;
            var current = _brightnessPercent;
            if (!_brightnessAvailable ||
                Environment.TickCount64 - _lastBrightnessSetTick > 800)
            {
                var read = await Task.Run(() =>
                {
                    var ok = _brightness.TryGetBrightness(out var value);
                    return (Ok: ok, Value: value);
                });
                if (IsDisposed || _closing) return;
                if (!read.Ok)
                {
                    _brightnessAvailable = false;
                    _quickSettingsView?.RefreshView();
                    return;
                }
                current = read.Value;
                _brightnessPercent = current;
                _brightnessAvailable = true;
            }
            await ApplyBrightnessCoreAsync(QuickControlMath.Step(current, delta));
        }
        catch (Exception ex)
        {
            _fileLog.Write("WARN", "Brillo: " + ex.Message);
        }
        finally
        {
            _brightnessGate.Release();
        }
    }

    private async Task ApplyBrightnessCoreAsync(int target)
    {
        target = QuickControlMath.ClampPercent(target);
        var applied = await Task.Run(() => _brightness.TrySetBrightness(target));
        if (IsDisposed || _closing) return;
        if (!applied)
        {
            _brightnessAvailable = false;
            _fileLog.Write("WARN", "Brillo: no se pudo aplicar " + target + " %.");
            ShowToast("No se pudo cambiar el brillo de la pantalla.", LogLevel.Warning);
            _quickSettingsView?.RefreshView();
            return;
        }

        if (IsDisposed || _closing) return;
        _brightnessAvailable = true;
        _brightnessPercent = target;
        _lastBrightnessSetTick = Environment.TickCount64;
        _osd.ShowBrightness(_brightnessPercent);
        _quickSettingsView?.RefreshView();
    }

    public void SetVolumePercent(int percent)
    {
        if (_demo || _closing) return;
        if (!_volumeAvailable && !_volume.IsAvailable)
        {
            _volumeAvailable = false;
            _quickSettingsView?.RefreshView();
            return;
        }
        if (_volumeMuted) _volume.TrySetMuted(false);
        if (!_volume.TrySetPercent(QuickControlMath.ClampPercent(percent)))
        {
            VolumeFailed();
            return;
        }
        RefreshVolumeState(showOsd: true);
    }

    public void StepVolume(int delta)
    {
        if (_demo || _closing) return;
        if (!_volume.TryGetState(out var state))
        {
            VolumeFailed();
            return;
        }
        _volumeAvailable = true;
        _volumePercent = state.Percent;
        _volumeMuted = state.Muted;
        SetVolumePercent(QuickControlMath.Step(state.Percent, delta));
    }

    public void SetVolumeMuted(bool muted)
    {
        if (_demo || _closing) return;
        if (!_volumeAvailable && !_volume.IsAvailable)
        {
            _volumeAvailable = false;
            _quickSettingsView?.RefreshView();
            return;
        }
        if (!_volume.TrySetMuted(muted))
        {
            VolumeFailed();
            return;
        }
        RefreshVolumeState(showOsd: true);
    }

    private void RefreshVolumeState(bool showOsd)
    {
        if (_demo || _closing) return;
        if (!_volume.TryGetState(out var state))
        {
            VolumeFailed();
            return;
        }
        _volumeAvailable = true;
        _volumePercent = state.Percent;
        _volumeMuted = state.Muted;
        if (showOsd) _osd.ShowVolume(state.Percent, state.Muted);
        _quickSettingsView?.RefreshView();
    }

    private void VolumeFailed()
    {
        _volumeAvailable = false;
        _fileLog.Write("WARN", "Volumen: " + (_volume.Error ?? "no disponible."));
        if (!IsDisposed && !_closing)
            ShowToast("No se pudo cambiar el volumen del sistema.", LogLevel.Warning);
        _quickSettingsView?.RefreshView();
    }

    private void OnVolumeChanged(AudioVolumeState state)
    {
        if (IsDisposed || _closing || _demo) return;
        if (!IsHandleCreated) return;
        if (InvokeRequired)
        {
            try { BeginInvoke(new Action<AudioVolumeState>(OnVolumeChanged), state); } catch { }
            return;
        }
        _volumeAvailable = true;
        _volumePercent = state.Percent;
        _volumeMuted = state.Muted;
        if (_started) _osd.ShowVolume(state.Percent, state.Muted);
        _quickSettingsView?.RefreshView();
    }

    public void ShowBrightnessOsdPreview()
    {
        if (_demo) _osd.ShowBrightness(70);
        else _osd.ShowBrightness(_brightnessAvailable ? _brightnessPercent : 70);
    }

    public void ShowVolumeOsdPreview()
    {
        if (_demo) _osd.ShowVolume(50, false);
        else _osd.ShowVolume(_volumeAvailable ? _volumePercent : 50,
            _volumeAvailable && _volumeMuted);
    }

    public void UpdateAutomationFromView(
        bool enabled,
        FanMode? acProfile,
        FanMode? batteryProfile,
        IReadOnlyList<GameProfileRule> rules,
        int hotkeyDurationMinutes)
    {
        _controller.UpdateAutomationSettings(enabled, acProfile, batteryProfile, rules, hotkeyDurationMinutes);
        PersistSettings();
        UpdateAllFromState(_controller.State);
    }

    public void UpdateTrayPreference(bool enabled)
    {
        _controller.UpdateMinimizeToTrayOnClose(enabled);
        PersistSettings();
    }

    public async Task<bool> ActivateTemporaryMaxAsync(int minutes)
    {
        if (_closing || _busy) return false;
        _busy = true;
        Cursor = Cursors.AppStarting;
        HotkeyToggleResult? result = null;
        try
        {
            result = await Task.Run(() => _controller.ActivateTemporaryMax(minutes));
        }
        catch (Exception ex)
        {
            _fileLog.Write("ERROR", "Máximo temporal: " + ex.Message);
            ShowToast("No se pudo activar el máximo temporal: " + ex.Message, LogLevel.Error);
        }
        finally
        {
            _busy = false;
            Cursor = Cursors.Default;
        }
        if (result is not null)
        {
            var level = result.Outcome == HotkeyToggleOutcome.Failed ? LogLevel.Error :
                result.Outcome == HotkeyToggleOutcome.Activated ? LogLevel.Warning : LogLevel.Info;
            ShowToast(result.Message, level);
        }
        if (!IsDisposed) UpdateAllFromState(_controller.State);
        return result is not null && result.Outcome != HotkeyToggleOutcome.Failed;
    }

    public async Task<bool> CancelTemporaryMaxAsync()
    {
        if (_closing || _busy) return false;
        if (!_controller.State.HotkeyOverride) return true;
        _busy = true;
        Cursor = Cursors.AppStarting;
        HotkeyToggleResult? result = null;
        try
        {
            result = await Task.Run(() => _controller.ToggleMaxFanHotkey());
        }
        catch (Exception ex)
        {
            _fileLog.Write("ERROR", "Cancelar máximo temporal: " + ex.Message);
            ShowToast("No se pudo cancelar el máximo temporal: " + ex.Message, LogLevel.Error);
        }
        finally
        {
            _busy = false;
            Cursor = Cursors.Default;
        }
        if (result is not null)
            ShowToast(result.Message, result.Outcome == HotkeyToggleOutcome.Failed ? LogLevel.Error : LogLevel.Success);
        if (!IsDisposed) UpdateAllFromState(_controller.State);
        return result is not null && result.Outcome != HotkeyToggleOutcome.Failed;
    }

    public async Task<bool> StartThermalTestAsync(int seconds)
    {
        if (_closing || _busy || _controller.IsThermalTestActive) return false;
        _busy = true;
        Cursor = Cursors.AppStarting;
        var started = false;
        var message = string.Empty;
        try
        {
            (started, message) = await Task.Run(() =>
            {
                var ok = _controller.StartThermalTest(seconds, out var text);
                return (ok, text);
            });
            if (started)
            {
                _thermalLoad.Start(TimeSpan.FromSeconds(seconds));
                PersistSettings();
                ShowToast(message, LogLevel.Info);
            }
            else
            {
                ShowToast(message, LogLevel.Warning);
            }
        }
        catch (Exception ex)
        {
            _thermalLoad.Stop();
            _fileLog.Write("ERROR", "Iniciar test térmico: " + ex.Message);
            ShowToast("No se pudo iniciar el test térmico: " + ex.Message, LogLevel.Error);
        }
        finally
        {
            _busy = false;
            Cursor = Cursors.Default;
        }
        if (!IsDisposed)
        {
            UpdateAllFromState(_controller.State);
            if (_currentPage == DiagnosticsPage) _diagnostics.OnActivated();
        }
        return started;
    }

    public async Task StopThermalTestAsync()
    {
        _thermalLoad.Stop();
        if (!_controller.IsThermalTestActive) return;
        try
        {
            await Task.Run(() => _controller.StopThermalTest());
        }
        catch (Exception ex)
        {
            _fileLog.Write("ERROR", "Detener test térmico: " + ex.Message);
        }
        ShowToast("Test térmico detenido.", LogLevel.Info);
        if (!IsDisposed) UpdateAllFromState(_controller.State);
    }

    public void UpdateCalibrationPreferences(int targetC, int stageSeconds)
    {
        _controller.UpdateCurveCalibrationPreferences(targetC, stageSeconds);
        PersistSettings();
    }

    public async Task<bool> StartCurveCalibrationAsync(CurveCalibrationOptions options)
    {
        if (_closing || _busy || _controller.IsThermalTestActive || _controller.IsCurveCalibrationActive)
            return false;
        _busy = true;
        Cursor = Cursors.AppStarting;
        var started = false;
        var message = string.Empty;
        try
        {
            (started, message) = await Task.Run(() =>
            {
                var ok = _controller.StartCurveCalibration(options, out var text);
                return (ok, text);
            });
            if (started)
            {
                var status = _controller.GetCurveCalibrationStatus();
                var steps = Math.Max(1, options.LoadSteps?.Length ?? 4);
                var maxSeconds = steps * (Math.Max(5, options.SecondsPerStage) +
                                          Math.Max(0, options.MaxExtensionSeconds)) + 60;
                _calibrationLoad.Start(
                    TimeSpan.FromSeconds(maxSeconds),
                    status.CurrentLoadPercent > 0 ? status.CurrentLoadPercent : 25);
                if (!_controller.IsCurveCalibrationActive) _calibrationLoad.Stop();
                PersistSettings();
                ShowToast(
                    $"Calibración iniciada · objetivo {options.TargetTemperatureC:0} °C · " +
                    $"{options.SecondsPerStage} s por fase.",
                    LogLevel.Info);
            }
            else
            {
                ShowToast(message, LogLevel.Warning);
            }
        }
        catch (Exception ex)
        {
            _calibrationLoad.Stop();
            _fileLog.Write("ERROR", "Iniciar calibración: " + ex.Message);
            ShowToast("No se pudo iniciar la calibración: " + ex.Message, LogLevel.Error);
        }
        finally
        {
            _busy = false;
            Cursor = Cursors.Default;
        }
        if (!IsDisposed)
        {
            UpdateAllFromState(_controller.State);
            if (_currentPage == DiagnosticsPage) _diagnostics.OnActivated();
        }
        return started;
    }

    public async Task StopCurveCalibrationAsync()
    {
        _calibrationLoad.Stop();
        if (!_controller.IsCurveCalibrationActive) return;
        try
        {
            await Task.Run(() => _controller.StopCurveCalibration());
        }
        catch (Exception ex)
        {
            _fileLog.Write("ERROR", "Detener calibración: " + ex.Message);
        }
        if (!IsDisposed)
        {
            UpdateAllFromState(_controller.State);
            if (_currentPage == DiagnosticsPage) _diagnostics.OnActivated();
        }
    }

    private void OnCurveCalibrationUpdated(CurveCalibrationStatus status)
    {
        if (status.IsActive) _calibrationLoad.SetLoadPercent(status.CurrentLoadPercent);
        else _calibrationLoad.Stop();
        if (IsDisposed || !IsHandleCreated) return;
        if (InvokeRequired)
        {
            try { BeginInvoke(new Action<CurveCalibrationStatus>(OnCurveCalibrationUpdated), status); } catch { }
            return;
        }
        if (!status.IsActive && status.Result is { } result)
        {
            if (result.Phase == CurveCalibrationPhase.Completed)
            {
                PersistSettings();
                ShowToast(
                    $"Curva óptima aplicada: {result.FinalCurve.Count} puntos · " +
                    $"objetivo {result.Options.TargetTemperatureC:0} °C.",
                    LogLevel.Success);
            }
            else if (result.Phase == CurveCalibrationPhase.Cancelled)
            {
                ShowToast("Calibración cancelada; se restauró el perfil anterior.", LogLevel.Info);
            }
            else
            {
                ShowToast("Calibración detenida; se restauró el perfil Normal.", LogLevel.Warning);
            }
            UpdateAllFromState(_controller.State);
            if (_currentPage == DiagnosticsPage) _diagnostics.OnActivated();
        }
    }

    private void OnTemporaryMaxExpired(ThermalState state, string message)
    {
        if (IsDisposed || !IsHandleCreated) return;
        if (InvokeRequired)
        {
            try { BeginInvoke(new Action<ThermalState, string>(OnTemporaryMaxExpired), state, message); } catch { }
            return;
        }
        ShowToast(message, LogLevel.Warning);
    }

    private void InitializeTray()
    {
        _trayMenu = new ContextMenuStrip { ShowImageMargin = false, ShowCheckMargin = true, Renderer = new DarkMenuRenderer() };
        _trayOpen = new ToolStripMenuItem("Abrir AORUS 15G · Thermal Control");
        _trayOpen.Click += (_, _) => RestoreFromTray();
        _trayStatus = new ToolStripMenuItem("—") { Enabled = false };
        _trayMenu.Items.Add(_trayOpen);
        _trayMenu.Items.Add(_trayStatus);
        _trayMenu.Items.Add(new ToolStripSeparator());
        foreach (var mode in new[] { FanMode.Normal, FanMode.Quiet, FanMode.Gaming, FanMode.Turbo, FanMode.Curve })
        {
            var captured = mode;
            var item = new ToolStripMenuItem(FanModes.Label(mode));
            item.Click += async (_, _) => await ApplyFanModeAsync(captured);
            _trayModeItems[mode] = item;
            _trayMenu.Items.Add(item);
        }
        _trayMenu.Items.Add(new ToolStripSeparator());
        var maxMenu = new ToolStripMenuItem("Máximo temporal (Fn+F1)");
        foreach (var minutes in new[] { 5, 10, 15, 30 })
        {
            var captured = minutes;
            var item = new ToolStripMenuItem($"{minutes} minutos");
            item.Click += async (_, _) => await ActivateTemporaryMaxAsync(captured);
            _trayMaxItems[minutes] = item;
            maxMenu.DropDownItems.Add(item);
        }
        maxMenu.DropDownItems.Add(new ToolStripSeparator());
        _trayMaxHold = new ToolStripMenuItem("Hasta pulsar Fn+F1 otra vez");
        _trayMaxHold.Click += async (_, _) => await ActivateTemporaryMaxAsync(0);
        maxMenu.DropDownItems.Add(_trayMaxHold);
        _trayCancelMax = new ToolStripMenuItem("Cancelar máximo temporal");
        _trayCancelMax.Click += async (_, _) => await CancelTemporaryMaxAsync();
        maxMenu.DropDownItems.Add(_trayCancelMax);
        _trayMenu.Items.Add(maxMenu);
        _trayMenu.Items.Add(new ToolStripSeparator());
        _trayHud = new ToolStripMenuItem("Mostrar HUD compacto");
        _trayHud.Click += (_, _) => SetHudEnabled(!IsHudVisible);
        _trayMenu.Items.Add(_trayHud);
        _trayQuickSettings = new ToolStripMenuItem("Brillo y sonido");
        _trayQuickSettings.Click += (_, _) =>
        {
            RestoreFromTray();
            ShowPage(QuickSettingsPage);
        };
        _trayMenu.Items.Add(_trayQuickSettings);
        _trayMenu.Items.Add(new ToolStripSeparator());
        _trayExit = new ToolStripMenuItem("Salir (restaurar Normal)");
        _trayExit.Click += (_, _) => ExitFromTray();
        _trayMenu.Items.Add(_trayExit);
        _trayMenu.Opening += (_, _) => UpdateTrayMenuState();

        _trayIcon = new NotifyIcon
        {
            Icon = _appIcon ?? SystemIcons.Application,
            Text = "AORUS 15G · Thermal Control",
            ContextMenuStrip = _trayMenu,
            Visible = true
        };
        _trayIcon.DoubleClick += (_, _) => RestoreFromTray();
        _trayIcon.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left) RestoreFromTray();
        };
    }

    private void UpdateTrayMenuState()
    {
        if (_trayMenu is null || _trayStatus is null) return;
        var state = _controller.State;
        var fwOk = state.FirmwareAvailable || _demo;
        var mode = state.CurveCalibrationActive ? "Calibrando curva" :
            state.HotkeyOverride ? "Máximo temporal" :
            state.GuardActive ? "Guardián térmico" : FanModes.Label(state.Mode);
        _trayStatus.Text = $"Perfil: {mode}" +
                           (state.EffectivePercent is int pct ? $" · {pct} %" : string.Empty);
        foreach (var pair in _trayModeItems)
        {
            pair.Value.Checked = !state.HotkeyOverride && state.Mode == pair.Key;
            pair.Value.Enabled = fwOk && !state.ThermalTestActive && !state.CurveCalibrationActive;
        }
        foreach (var item in _trayMaxItems.Values)
            item.Enabled = fwOk && !state.ThermalTestActive && !state.CurveCalibrationActive;
        if (_trayMaxHold is not null)
            _trayMaxHold.Enabled = fwOk && !state.ThermalTestActive && !state.CurveCalibrationActive;
        if (_trayCancelMax is not null)
            _trayCancelMax.Enabled = state.HotkeyOverride && !state.ThermalTestActive && !state.CurveCalibrationActive;
        if (_trayHud is not null)
        {
            _trayHud.Checked = IsHudVisible;
            _trayHud.Enabled = !_closing;
        }
        if (_trayQuickSettings is not null) _trayQuickSettings.Enabled = !_closing;
    }

    private void RestoreFromTray()
    {
        if (IsDisposed) return;
        Opacity = 1;
        ShowInTaskbar = true;
        if (!Visible) Show();
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        Activate();
        BringToFront();
    }

    private void ExitFromTray()
    {
        ExitApplication();
    }

    /// <summary>Cierra de verdad la aplicación (no la oculta en la bandeja).</summary>
    public void ExitApplication()
    {
        _forceExit = true;
        Close();
    }

    public void ShowMainWindow()
    {
        if (IsDisposed) return;
        if (InvokeRequired)
        {
            try { BeginInvoke(new Action(ShowMainWindow)); } catch { }
            return;
        }
        RestoreFromTray();
    }

    public void SetHudEnabled(bool enabled, bool persist = true)
    {
        if (IsDisposed) return;
        if (enabled)
        {
            _hud ??= new HudForm(this);
            _hud.ShowHud();
        }
        else
        {
            _hud?.HideHud();
        }
        _controller.UpdateShowHud(enabled);
        if (persist) PersistSettings();
        UpdateTrayMenuState();
        if (!IsDisposed) _systemView.UpdateState(_controller.State);
    }

    public void SetThermalLoggingEnabled(bool enabled)
    {
        _controller.UpdateThermalLoggingEnabled(enabled);
        _thermalLogger.Enabled = enabled;
        PersistSettings();
        ShowToast(
            enabled
                ? "Registro térmico continuo activado: una fila cada 2 s en la carpeta de registros."
                : "Registro térmico continuo desactivado.",
            enabled ? LogLevel.Success : LogLevel.Info);
        if (!IsDisposed) _systemView.UpdateState(_controller.State);
    }

    public bool ExportThermalLog(string targetPath, out string error) =>
        _thermalLogger.ExportCurrent(targetPath, out error);

    public void OpenThermalLogFolder()
    {
        try
        {
            Directory.CreateDirectory(_thermalLogger.DirectoryPath);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{_thermalLogger.DirectoryPath}\"")
            {
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            ShowToast("No se pudo abrir la carpeta de registros: " + ex.Message, LogLevel.Warning);
        }
    }

    public StartupRegistrationStatus GetStartWithWindowsStatus()
    {
        if (_demo)
            return new StartupRegistrationStatus
            {
                Supported = false,
                Detail = "Modo demo: no se crea ninguna tarea programada."
            };
        return WindowsStartupManager.GetStatus(Environment.ProcessPath);
    }

    public async Task<bool> SetStartWithWindowsAsync(bool enabled)
    {
        if (_demo)
        {
            ShowToast("El inicio con Windows solo se puede configurar desde la app publicada.", LogLevel.Info);
            return false;
        }
        if (_closing || _busy) return false;
        var executable = Environment.ProcessPath ?? string.Empty;
        if (enabled && IsInUserProfile(executable))
        {
            var choice = MessageBox.Show(
                "La carpeta de la aplicación está dentro de tu perfil de usuario, que puedes modificar " +
                "sin permisos de administrador.\n\n" +
                "El inicio con Windows creará una tarea que ejecuta este ejecutable con privilegios altos al " +
                "iniciar sesión. Para mayor seguridad, mueve la carpeta de la app a una ubicación que solo " +
                "puedan modificar los administradores (por ejemplo, C:\\Program Files\\Aorus15GThermal) antes " +
                "de activarlo.\n\n" +
                "¿Quieres activar el inicio con Windows de todos modos?",
                "AORUS 15G · Thermal Control",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2);
            if (choice != DialogResult.Yes) return false;
        }
        _busy = true;
        Cursor = Cursors.AppStarting;
        var ok = false;
        var error = string.Empty;
        try
        {
            (ok, error) = await Task.Run(() =>
            {
                var success = WindowsStartupManager.SetEnabled(enabled, executable, out var message);
                return (success, message);
            });
            var title = enabled ? "Inicio con Windows activado" : "Inicio con Windows desactivado";
            _fileLog.Write(ok ? "INFO" : "WARN", title + (ok ? "." : ": " + error));
            ShowToast(ok ? title + "." : "No se pudo cambiar el inicio con Windows: " + error,
                ok ? LogLevel.Success : LogLevel.Error);
        }
        catch (Exception ex)
        {
            _fileLog.Write("ERROR", "Inicio con Windows: " + ex.Message);
            ShowToast("No se pudo cambiar el inicio con Windows: " + ex.Message, LogLevel.Error);
        }
        finally
        {
            _busy = false;
            Cursor = Cursors.Default;
        }
        if (!IsDisposed) _systemView.OnActivated();
        return ok;
    }

    private static bool IsInUserProfile(string path)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(path)) return false;
            var fullPath = Path.GetFullPath(path);
            var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrWhiteSpace(userProfile) &&
                fullPath.StartsWith(Path.GetFullPath(userProfile), StringComparison.OrdinalIgnoreCase))
                return true;
            var temp = Path.GetTempPath();
            return fullPath.StartsWith(Path.GetFullPath(temp), StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    public void SetPowerModeLinkEnabled(bool enabled)
    {
        if (_closing) return;
        _controller.UpdatePowerModeLinkEnabled(enabled);
        PersistSettings();
        if (enabled)
        {
            _lastLinkedFanMode = null;
            if (!_demo && _powerMode.IsAvailable)
            {
                ApplyWindowsPowerLink(_controller.State, force: true);
                ShowToast("Enlace con el modo de energía de Windows activado.", LogLevel.Success);
            }
            else
            {
                ShowToast(
                    _demo
                        ? "El enlace de energía no se aplica en modo demo."
                        : "El modo de energía de Windows no está disponible en este sistema.",
                    LogLevel.Warning);
            }
        }
        else
        {
            _lastLinkedFanMode = null;
            RestoreWindowsPowerLink();
            ShowToast("Enlace con el modo de energía de Windows desactivado.", LogLevel.Info);
        }
        if (!IsDisposed) _systemView.UpdateState(_controller.State);
    }

    public WindowsPowerMode GetCurrentWindowsPowerMode() => _powerMode.GetCurrentMode();

    private void ApplyWindowsPowerLink(ThermalState state, bool force = false)
    {
        if (_demo || _closing || !_powerMode.IsAvailable) return;
        if (!_controller.SnapshotSettings().PowerModeLinkEnabled) return;
        if (!force && _lastLinkedFanMode == state.Mode) return;
        var wanted = WindowsPowerLink.ForProfile(state.Mode);
        if (_powerMode.TrySet(wanted, out var error))
        {
            _powerLinkApplied = true;
            _lastLinkedFanMode = state.Mode;
            _fileLog.Write("INFO",
                $"Modo de energía de Windows: {WindowsPowerLink.Label(wanted)} (perfil {FanModes.Label(state.Mode)}).");
        }
        else
        {
            _lastLinkedFanMode = state.Mode;
            _fileLog.Write("WARN", "No se pudo aplicar el modo de energía de Windows: " + error);
            if (!_powerModeErrorShown)
            {
                _powerModeErrorShown = true;
                ShowToast("No se pudo aplicar el modo de energía de Windows: " + error, LogLevel.Warning);
            }
        }
    }

    private void RestoreWindowsPowerLink()
    {
        if (_demo || !_powerLinkApplied) return;
        if (_powerMode.TryRestoreOriginal(out var error))
        {
            _powerLinkApplied = false;
            _fileLog.Write("INFO", "Modo de energía de Windows restaurado al modo original.");
        }
        else
        {
            _fileLog.Write("WARN", "No se pudo restaurar el modo de energía de Windows: " + error);
        }
    }

    private void UpdateTrayText(ThermalState state)
    {
        if (_trayIcon is null) return;
        var frame = _controller.Snapshot?.Frame;
        var mode = state.CurveCalibrationActive ? "Calibrando" :
            state.HotkeyOverride ? "Máximo F1" :
            state.GuardActive ? "Guardián" : FanModes.Label(state.Mode);
        var cpu = frame?.CpuTemp is double c ? $"{c:0}°" : "—";
        var gpu = frame?.GpuTemp is double g ? $"{g:0}°" : "—";
        var text = $"CPU {cpu} · GPU {gpu} · {mode}";
        if (text.Length > 63) text = text[..63];
        _trayIcon.Text = text;
    }

    private void OnControllerTick(SensorSnapshot snapshot, ThermalState state)
    {
        if (IsDisposed) return;
        _thermalLogger.Append(snapshot, state);
        if (!IsHandleCreated) return;
        if (InvokeRequired)
        {
            try { BeginInvoke(new Action<SensorSnapshot, ThermalState>(OnControllerTick), snapshot, state); } catch { }
            return;
        }
        _dashboard.UpdateData(snapshot, state);
        UpdateHeader(state);
    }

    private void OnControllerStateChanged(ThermalState state)
    {
        if (IsDisposed || !IsHandleCreated) return;
        if (InvokeRequired)
        {
            try { BeginInvoke(new Action<ThermalState>(OnControllerStateChanged), state); } catch { }
            return;
        }
        ApplyWindowsPowerLink(state);
        UpdateAllFromState(state);
    }

    private void UpdateAllFromState(ThermalState state)
    {
        _dashboard.UpdateState(state);
        _fans.UpdateState(state);
        _curve.UpdateState(state);
        _curveCalibrationView.UpdateState(state);
        _automation.UpdateState(state);
        _systemView.UpdateState(state);
        UpdateHeader(state);
    }

    private void UpdateHeader(ThermalState state)
    {
        var simulation = state.FirmwareStatus.StartsWith("SIMULACIÓN", StringComparison.OrdinalIgnoreCase) || _demo;
        if (simulation)
            SetPill(_wmiPill, "SIMULACIÓN", Theme.Amber);
        else if (state.FirmwareAvailable)
            SetPill(_wmiPill, "WMI conectado", Theme.Green);
        else
            SetPill(_wmiPill, "WMI no disponible", Theme.Red);

        if (!simulation && !state.FirmwareAvailable)
            SetPill(_modePill, "Sin control", Theme.Red);
        else if (state.CurveCalibrationActive)
            SetPill(_modePill, "Calibrando curva", Theme.Amber);
        else if (state.HotkeyOverride)
        {
            var maxText = "Máximo F1";
            if (state.TemporaryMaxUntil is DateTime until)
            {
                var remaining = until - DateTime.Now;
                if (remaining < TimeSpan.Zero) remaining = TimeSpan.Zero;
                maxText = $"Máximo F1 · {(int)remaining.TotalMinutes:00}:{remaining.Seconds:00}";
            }
            SetPill(_modePill, maxText, Theme.Amber);
        }
        else if (state.GuardActive)
            SetPill(_modePill, "Guardián térmico", Theme.Amber);
        else if (state.CurveFallback)
            SetPill(_modePill, "Respaldo Normal", Theme.Amber);
        else
            SetPill(_modePill, FanModes.Label(state.Mode), state.Mode == FanMode.Turbo ? Theme.Amber : Theme.Accent);

        if (!simulation && !state.FirmwareAvailable)
            SetPill(_outputPill, "Salida —", Theme.Faint);
        else if (state.EffectivePercent is int percent)
            SetPill(_outputPill, $"Salida {percent} %", state.GuardActive || state.HotkeyOverride || state.CurveCalibrationActive ? Theme.Amber : Theme.Accent);
        else if (state.Mode is FanMode.Normal or FanMode.Quiet or FanMode.Gaming && !state.CurveFallback)
            SetPill(_outputPill, "Salida automática", Theme.Muted);
        else if (state.CurveFallback)
            SetPill(_outputPill, "Salida de respaldo", Theme.Amber);
        else
            SetPill(_outputPill, "Salida —", Theme.Faint);

        LayoutHeader();
        UpdateTrayText(state);
    }

    private void SetPill(PillLabel pill, string text, Color color)
    {
        pill.Text = text;
        pill.PillColor = Theme.Alpha(color, 24);
        pill.PillBorder = Theme.Alpha(color, 85);
        pill.TextColor = color;
        pill.Dot = true;
        var width = TextRenderer.MeasureText(text, pill.Font, new Size(int.MaxValue, int.MaxValue),
            TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
        pill.Width = Math.Clamp(width + 38, 86, 236);
        pill.Invalidate();
    }

    private void LayoutHeader()
    {
        if (ClientSize.Width < 100) return;
        var right = ClientSize.Width - 22;
        _normalButton.SetBounds(right - 112, 20, 112, 36);
        var cursor = _normalButton.Left - 10;
        foreach (var pill in new[] { _outputPill, _modePill, _wmiPill })
        {
            pill.SetBounds(cursor - pill.Width, 24, pill.Width, 28);
            cursor = pill.Left - 8;
        }
        var titleX = SidebarWidth + 24;
        var titleWidth = Math.Max(140, _wmiPill.Left - titleX - 18);
        _pageTitle.SetBounds(titleX, 12, titleWidth, 32);
        _pageSubtitle.SetBounds(titleX, 43, titleWidth, 22);
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        // El constructor base puede provocar un Layout antes de que existan
        // nuestros controles; en ese momento no hay nada que recolocar.
        if (_pages is null || _logo is null || _nav is null || _sideCard is null ||
            _pageTitle is null || _toast is null || _wmiPill is null ||
            _normalButton is null || _versionLabel is null)
            return;
        if (ClientSize.Width < 300 || ClientSize.Height < 300) return;
        var w = ClientSize.Width;
        var h = ClientSize.Height;

        _logo.SetBounds(18, 22, 40, 40);
        _brandModel.SetBounds(68, 17, 142, 24);
        _brandSub.SetBounds(68, 39, 142, 16);
        _brandTag.SetBounds(68, 54, 142, 17);
        // Con nueve apartados hay que compactar la barra en la altura mínima
        // para que el último botón no pise la tarjeta de seguridad.
        var compactNav = h < 760;
        var navTop = compactNav ? 98 : 104;
        var navHeight = compactNav ? 40 : 42;
        var navPitch = compactNav ? 44 : 46;
        for (var i = 0; i < _nav.Length; i++)
            _nav[i].SetBounds(14, navTop + i * navPitch, 194, navHeight);
        _sideCard.SetBounds(14, h - 204, 194, 134);
        _versionLabel.SetBounds(20, h - 36, 190, 18);
        _demoLabel.SetBounds(20, h - 54, 190, 18);

        LayoutHeader();
        var content = new Rectangle(SidebarWidth + 24, HeaderHeight + 6, w - SidebarWidth - 48, h - HeaderHeight - 68);
        foreach (var page in _pages) page.Bounds = content;
        _toast.SetBounds(content.Left, h - 54, content.Width, 30);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var sidebarBrush = new SolidBrush(Theme.Sidebar))
            g.FillRectangle(sidebarBrush, 0, 0, SidebarWidth, ClientSize.Height);
        using var borderPen = new Pen(Theme.BorderSoft, 1f);
        g.DrawLine(borderPen, SidebarWidth, 0, SidebarWidth, ClientSize.Height);
        g.DrawLine(borderPen, SidebarWidth, HeaderHeight, ClientSize.Width, HeaderHeight);
    }

    protected override void WndProc(ref Message m)
    {
        const int wmInput = 0x00FF;
        const int wmQueryEndSession = 0x0011;
        const int wmEndSession = 0x0016;
        if (m.Msg == wmQueryEndSession || m.Msg == wmEndSession)
        {
            _sessionEnding = true;
            _forceExit = true;
        }
        if (m.Msg == wmInput && _fnF1Hotkey.IsRegistered)
        {
            try
            {
                var action = _fnF1Hotkey.ReadAction(m.LParam);
                if (action == VendorHidAction.FnF1)
                {
                    var now = Environment.TickCount64;
                    // Una pulsación puede generar varios mensajes; se evita un doble toggle.
                    if (now - _lastHotkeyTick >= 600)
                    {
                        _lastHotkeyTick = now;
                        _ = HandleFnF1Async();
                    }
                }
                else if (action is VendorHidAction.BrightnessDown or VendorHidAction.BrightnessUp)
                {
                    var now = Environment.TickCount64;
                    if (now - _lastBrightnessKeyTick >= 90)
                    {
                        _lastBrightnessKeyTick = now;
                        var direction = action == VendorHidAction.BrightnessUp
                            ? QuickControlMath.BrightnessStep
                            : -QuickControlMath.BrightnessStep;
                        _ = StepBrightnessAsync(direction);
                    }
                }
            }
            catch (Exception ex)
            {
                _fileLog.Write("WARN", "Fn+F1: " + ex.Message);
            }
        }
        base.WndProc(ref m);
    }

    private async Task HandleFnF1Async()
    {
        if (_closing || _busy) return;
        _busy = true;
        Cursor = Cursors.AppStarting;
        HotkeyToggleResult? result = null;
        try
        {
            result = await Task.Run(() => _controller.ToggleMaxFanHotkey());
        }
        catch (Exception ex)
        {
            _fileLog.Write("ERROR", "Fn+F1: " + ex.Message);
            ShowToast("Fn+F1: error al cambiar el máximo temporal: " + ex.Message, LogLevel.Error);
        }
        finally
        {
            _busy = false;
            Cursor = Cursors.Default;
        }

        if (result is not null)
        {
            var level = result.Outcome switch
            {
                HotkeyToggleOutcome.Activated => LogLevel.Warning,
                HotkeyToggleOutcome.Restored => LogLevel.Success,
                HotkeyToggleOutcome.NoChange => LogLevel.Info,
                _ => LogLevel.Error
            };
            ShowToast(result.Message, level);
        }
        if (!IsDisposed)
        {
            UpdateAllFromState(_controller.State);
            if (_currentPage == DiagnosticsPage) _diagnostics.OnActivated();
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Control)
        {
            if (e.KeyCode is >= Keys.D1 and <= Keys.D9)
            {
                ShowPage(e.KeyCode - Keys.D1);
                e.Handled = true;
            }
            else if (e.KeyCode is >= Keys.NumPad1 and <= Keys.NumPad9)
            {
                ShowPage(e.KeyCode - Keys.NumPad1);
                e.Handled = true;
            }
        }
        base.OnKeyDown(e);
    }

    protected override async void OnFormClosing(FormClosingEventArgs e)
    {
        if (_allowClose)
        {
            base.OnFormClosing(e);
            return;
        }
        if (!_forceExit && !_sessionEnding && _controller.SnapshotSettings().MinimizeToTrayOnClose)
        {
            e.Cancel = true;
            if (_thermalLoad.IsRunning || _controller.IsThermalTestActive)
            {
                _thermalLoad.Stop();
                try { _controller.StopThermalTest(); } catch { }
            }
            if (_calibrationLoad.IsRunning || _controller.IsCurveCalibrationActive)
            {
                _calibrationLoad.Stop();
                try { await Task.Run(() => _controller.StopCurveCalibration()); } catch { }
            }
            Hide();
            ShowToast("AORUS 15G sigue en la bandeja. Usa el menú del icono para abrirlo o salir.", LogLevel.Info);
            return;
        }
        e.Cancel = true;
        if (_closing) return;
        _closing = true;
        _toastTimer.Stop();
        _toast.Visible = false;
        _osd.Hide();
        _thermalLoad.Stop();
        _calibrationLoad.Stop();
        RestoreWindowsPowerLink();

        PersistSettings();
        try
        {
            if (_startTask is not null) await _startTask;
        }
        catch
        {
        }
        try
        {
            await Task.Run(() => _controller.Shutdown());
        }
        catch (Exception ex)
        {
            _fileLog.Write("ERROR", "Cierre del controlador: " + ex.Message);
        }
        _thermalLogger.Close();
        _fileLog.Write("INFO", "Aplicación cerrada.");
        if (_trayIcon is not null) _trayIcon.Visible = false;
        _allowClose = true;
        Close();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        try { _updates.StatusChanged -= OnUpdateStatusChanged; } catch { }
        try { _volume.VolumeChanged -= OnVolumeChanged; } catch { }
        try { _controller.TemporaryMaxExpired -= OnTemporaryMaxExpired; } catch { }
        try { _controller.CurveCalibrationUpdated -= OnCurveCalibrationUpdated; } catch { }
        _fnF1Hotkey.Unregister();
        _updateTimer.Stop();
        _updateTimer.Dispose();
        _updates.Dispose();
        _volume.Dispose();
        _osd.Dispose();
        _brightnessGate.Dispose();
        _thermalLoad.Dispose();
        _calibrationLoad.Dispose();
        _thermalLogger.Dispose();
        if (_hud is not null)
        {
            _hud.Dispose();
            _hud = null;
        }
        if (_trayIcon is not null)
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            _trayIcon = null;
        }
        _trayMenu?.Dispose();
        _toastTimer.Stop();
        _toastTimer.Dispose();
        _tips.Dispose();
        _logo.Image = null;
        _logoImage?.Dispose();
        _appIcon?.Dispose();
        base.OnFormClosed(e);
    }
}
