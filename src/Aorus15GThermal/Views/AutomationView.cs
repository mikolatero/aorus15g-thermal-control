using Aorus15GThermal.Core;
using Aorus15GThermal.UI;
using PowerState = Aorus15GThermal.Core.PowerLineStatus;

namespace Aorus15GThermal.Views;

public sealed class AutomationView : UserControl
{
    public static readonly FanMode[] ModeChoices =
    {
        FanMode.Normal, FanMode.Quiet, FanMode.Gaming, FanMode.Turbo,
        FanMode.Fixed, FanMode.CappedAuto, FanMode.Curve
    };
    private static readonly int[] DurationChoices = { 0, 5, 10, 15, 30 };
    private static readonly string[] DurationLabels =
    {
        "Hasta pulsar Fn+F1 otra vez", "5 minutos", "10 minutos", "15 minutos", "30 minutos"
    };

    private readonly MainForm _host;
    private readonly CardPanel _energyCard;
    private readonly Label _energyTitle;
    private readonly Label _energyDesc;
    private readonly ToggleSwitch _enabledToggle;
    private readonly Label _powerStatus;
    private readonly Label _acLabel;
    private readonly Label _batteryLabel;
    private readonly ThemedSelector _acCombo;
    private readonly ThemedSelector _batteryCombo;

    private readonly CardPanel _gamesCard;
    private readonly Label _gamesTitle;
    private readonly Label _gamesDesc;
    private readonly ThemedSelector _newModeCombo;
    private readonly ThemedButton _addGameButton;
    private readonly RuleListControl _ruleList;
    private readonly List<GameProfileRule> _rules = new();

    private readonly CardPanel _trayCard;
    private readonly Label _trayTitle;
    private readonly Label _trayLabel;
    private readonly Label _trayHint;
    private readonly ToggleSwitch _trayToggle;
    private readonly Panel _sep1;
    private readonly Label _durationLabel;
    private readonly ThemedSelector _durationCombo;
    private readonly Label _durationHint;
    private readonly Panel _sep2;
    private readonly Label _quickTitle;
    private readonly List<ThemedButton> _quickButtons = new();
    private readonly ThemedButton _cancelTemporaryButton;
    private readonly Label _tempStatus;
    private bool _syncing;

    public AutomationView(MainForm host)
    {
        _host = host;
        BackColor = Theme.Bg;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);

        _energyCard = new CardPanel { BackColor = Theme.Card };
        _energyTitle = CardLabel("PERFILES AUTOMÁTICOS", Theme.Font(10.5f, FontStyle.Bold), Theme.Text);
        _energyDesc = CardLabel("Cambia de perfil al enchufar/desenchufar o al abrir un juego.", Theme.Font(8.5f), Theme.Muted);
        _enabledToggle = new ToggleSwitch { BackColor = Theme.Card };
        _enabledToggle.CheckedChanged += (_, _) => { if (!_syncing) ApplyAutomation(); };
        _powerStatus = CardLabel(string.Empty, Theme.Font(8.25f), Theme.Muted);
        _powerStatus.TextAlign = ContentAlignment.MiddleRight;
        _acLabel = CardLabel("CON CORRIENTE", Theme.Font(8f, FontStyle.Bold), Theme.Muted);
        _batteryLabel = CardLabel("CON BATERÍA", Theme.Font(8f, FontStyle.Bold), Theme.Muted);
        _acCombo = CreateModeCombo(includeKeep: true);
        _batteryCombo = CreateModeCombo(includeKeep: true);
        _acCombo.SelectedIndexChanged += (_, _) => { if (!_syncing) ApplyAutomation(); };
        _batteryCombo.SelectedIndexChanged += (_, _) => { if (!_syncing) ApplyAutomation(); };
        _energyCard.Controls.AddRange(new Control[]
        {
            _energyTitle, _energyDesc, _enabledToggle, _powerStatus,
            _acLabel, _batteryLabel, _acCombo, _batteryCombo
        });

        _gamesCard = new CardPanel { BackColor = Theme.Card };
        _gamesTitle = CardLabel("REGLAS POR JUEGO", Theme.Font(10.5f, FontStyle.Bold), Theme.Text);
        _gamesDesc = CardLabel("Se aplica el perfil del .exe detectado en primer plano; al salir vuelve el perfil base.", Theme.Font(8.25f), Theme.Muted);
        _newModeCombo = CreateModeCombo(includeKeep: false);
        _newModeCombo.SelectedIndex = Array.IndexOf(ModeChoices, FanMode.Gaming);
        _addGameButton = new ThemedButton
        {
            Text = "Añadir juego…",
            Kind = ButtonKind.Secondary,
            Font = Theme.Font(8.75f, FontStyle.Bold),
            CornerRadius = 9,
            SurfaceColor = Theme.Card
        };
        _addGameButton.Click += (_, _) => AddGame();
        _ruleList = new RuleListControl();
        _ruleList.RemoveRequested += RemoveGame;
        _gamesCard.Controls.AddRange(new Control[] { _gamesTitle, _gamesDesc, _newModeCombo, _addGameButton, _ruleList });

        _trayCard = new CardPanel { BackColor = Theme.Card };
        _trayTitle = CardLabel("BANDEJA Y ATAJO Fn+F1", Theme.Font(10.5f, FontStyle.Bold), Theme.Text);
        _trayLabel = CardLabel("Mantener en bandeja al cerrar", Theme.Font(9.25f, FontStyle.Bold), Theme.Text);
        _trayHint = CardLabel("Cerrar la ventana no detiene la app: sigue controlando los ventiladores. Usa «Salir» en la bandeja para cerrarla de verdad.", Theme.Font(8.25f), Theme.Muted);
        _trayToggle = new ToggleSwitch { BackColor = Theme.Card };
        _trayToggle.CheckedChanged += (_, _) => { if (!_syncing) _host.UpdateTrayPreference(_trayToggle.Checked); };
        _sep1 = new Panel { BackColor = Theme.BorderSoft, Height = 1 };
        _durationLabel = CardLabel("Duración de Fn+F1", Theme.Font(9.25f, FontStyle.Bold), Theme.Text);
        _durationCombo = new ThemedSelector();
        _durationCombo.AddItems(DurationLabels);
        _durationCombo.SelectedIndexChanged += (_, _) => { if (!_syncing) ApplyAutomation(); };
        _durationHint = CardLabel("0 = máximo hasta la segunda pulsación. El temporizador también se puede lanzar desde la bandeja.", Theme.Font(8.25f), Theme.Muted);
        _sep2 = new Panel { BackColor = Theme.BorderSoft, Height = 1 };
        _quickTitle = CardLabel("MÁXIMO TEMPORAL AHORA", Theme.Font(8f, FontStyle.Bold), Theme.Muted);
        foreach (var minutes in new[] { 5, 10, 15, 30 })
        {
            var button = new ThemedButton
            {
                Text = $"{minutes} min",
                Kind = ButtonKind.Secondary,
                Font = Theme.Font(8.5f, FontStyle.Bold),
                CornerRadius = 8,
                SurfaceColor = Theme.Card
            };
            var duration = minutes;
            button.Click += async (_, _) => await _host.ActivateTemporaryMaxAsync(duration);
            _quickButtons.Add(button);
        }
        _cancelTemporaryButton = new ThemedButton
        {
            Text = "Cancelar máximo temporal y volver al perfil anterior",
            Kind = ButtonKind.Danger,
            Font = Theme.Font(8.75f, FontStyle.Bold),
            CornerRadius = 9,
            SurfaceColor = Theme.Card
        };
        _cancelTemporaryButton.Click += async (_, _) => await _host.CancelTemporaryMaxAsync();
        _tempStatus = CardLabel("Sin máximo temporal activo.", Theme.Font(8.25f), Theme.Muted);
        _trayCard.Controls.AddRange(new Control[]
        {
            _trayTitle, _trayLabel, _trayHint, _trayToggle, _sep1, _durationLabel, _durationCombo,
            _durationHint, _sep2, _quickTitle, _cancelTemporaryButton, _tempStatus
        });
        _trayCard.Controls.AddRange(_quickButtons.Cast<Control>().ToArray());

        Controls.AddRange(new Control[] { _energyCard, _gamesCard, _trayCard });
        LoadFromSettings(host.Controller.SnapshotSettings());
        UpdateState(host.Controller.State);
    }

    private static Label CardLabel(string text, Font font, Color color) => new()
    {
        Text = text,
        Font = font,
        ForeColor = color,
        BackColor = Theme.Card,
        AutoEllipsis = true
    };

    private static ThemedSelector CreateModeCombo(bool includeKeep)
    {
        var selector = new ThemedSelector();
        if (includeKeep) selector.AddItems("No cambiar");
        selector.AddItems(ModeChoices.Select(FanModes.Label).ToArray());
        return selector;
    }

    private static int ModeIndex(FanMode? mode, bool includeKeep)
    {
        if (mode is null || !mode.HasValue) return 0;
        var index = Array.IndexOf(ModeChoices, mode.Value);
        return index < 0 ? 0 : index + (includeKeep ? 1 : 0);
    }

    private static FanMode? ModeFromIndex(int index, bool includeKeep)
    {
        var shifted = index - (includeKeep ? 1 : 0);
        return shifted >= 0 && shifted < ModeChoices.Length ? ModeChoices[shifted] : null;
    }

    private void LoadFromSettings(AppSettings settings)
    {
        _syncing = true;
        _enabledToggle.Checked = settings.AutoProfilesEnabled;
        _acCombo.SelectedIndex = Math.Clamp(ModeIndex(settings.AcProfile, true), 0, Math.Max(0, _acCombo.ItemCount - 1));
        _batteryCombo.SelectedIndex = Math.Clamp(ModeIndex(settings.BatteryProfile, true), 0, Math.Max(0, _batteryCombo.ItemCount - 1));
        _trayToggle.Checked = settings.MinimizeToTrayOnClose;
        var durationIndex = Array.IndexOf(DurationChoices, settings.HotkeyMaxDurationMinutes);
        _durationCombo.SelectedIndex = durationIndex >= 0 ? durationIndex : 0;
        _rules.Clear();
        _rules.AddRange(settings.GameRules.Select(r => r.Clone()));
        _ruleList.SetRules(_rules);
        _syncing = false;
    }

    private void ApplyAutomation()
    {
        if (_syncing) return;
        var duration = _durationCombo.SelectedIndex >= 0 && _durationCombo.SelectedIndex < DurationChoices.Length
            ? DurationChoices[_durationCombo.SelectedIndex]
            : 0;
        _host.UpdateAutomationFromView(
            _enabledToggle.Checked,
            ModeFromIndex(_acCombo.SelectedIndex, true),
            ModeFromIndex(_batteryCombo.SelectedIndex, true),
            _rules.Select(r => r.Clone()).ToList(),
            duration);
    }

    private void AddGame()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Elegir el ejecutable de un juego",
            Filter = "Aplicaciones (*.exe)|*.exe|Todos los archivos (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        var executable = Path.GetFileName(dialog.FileName);
        if (string.IsNullOrWhiteSpace(executable)) return;
        var mode = ModeFromIndex(_newModeCombo.SelectedIndex, false) ?? FanMode.Gaming;
        var existing = _rules.FirstOrDefault(r => r.Executable.Equals(executable, StringComparison.OrdinalIgnoreCase));
        if (existing is not null)
        {
            if (existing.Mode == mode)
            {
                _host.ShowToast($"{executable} ya tiene una regla con el perfil {FanModes.Label(mode)}.", LogLevel.Info);
                return;
            }
            existing.Mode = mode;
        }
        else
        {
            _rules.Add(new GameProfileRule { Executable = executable, Mode = mode });
        }
        _ruleList.SetRules(_rules);
        ApplyAutomation();
        _host.ShowToast($"Regla guardada: {executable} → {FanModes.Label(mode)}.", LogLevel.Success);
    }

    private void RemoveGame(string executable)
    {
        if (_rules.RemoveAll(r => r.Executable.Equals(executable, StringComparison.OrdinalIgnoreCase)) == 0) return;
        _ruleList.SetRules(_rules);
        ApplyAutomation();
        _host.ShowToast($"Regla eliminada: {executable}.", LogLevel.Info);
    }

    public void UpdateState(ThermalState state)
    {
        if (IsDisposed) return;
        var settings = _host.Controller.SnapshotSettings();
        // Sincroniza solo si los ajustes cambiaron desde fuera (trayectoria normal: los cambia esta vista).
        if (!SameRules(settings.GameRules, _rules) || _enabledToggle.Checked != settings.AutoProfilesEnabled ||
            ModeFromIndex(_acCombo.SelectedIndex, true) != settings.AcProfile ||
            ModeFromIndex(_batteryCombo.SelectedIndex, true) != settings.BatteryProfile)
        {
            LoadFromSettings(settings);
        }

        var power = state.PowerLine switch
        {
            PowerState.Ac => "corriente alterna",
            PowerState.Battery => "batería",
            _ => "alimentación desconocida"
        };
        var game = state.ActiveGameRuleExecutable is not null
            ? $"juego activo: {state.ActiveGameRuleExecutable}"
            : "sin juego activo";
        _powerStatus.Text = (state.AutoProfilesEnabled ? "Ahora: " : "Automatización desactivada · ") + power + " · " + game;
        _powerStatus.ForeColor = state.ActiveGameRuleExecutable is not null ? Theme.Accent : Theme.Muted;

        var fwOk = state.FirmwareAvailable || _host.IsDemo;
        foreach (var button in _quickButtons) button.Enabled = fwOk && !state.ThermalTestActive;
        _cancelTemporaryButton.Enabled = state.HotkeyOverride && !state.ThermalTestActive;
        if (state.ThermalTestActive)
        {
            _tempStatus.Text = "Test térmico en curso: el máximo temporal no está disponible.";
            _tempStatus.ForeColor = Theme.Amber;
        }
        else if (state.HotkeyOverride)
        {
            _tempStatus.Text = state.TemporaryMaxUntil is DateTime until
                ? $"Máximo temporal activo hasta las {until:HH:mm}."
                : "Máximo temporal activo sin límite de tiempo.";
            _tempStatus.ForeColor = Theme.Amber;
        }
        else
        {
            _tempStatus.Text = "Sin máximo temporal activo.";
            _tempStatus.ForeColor = Theme.Muted;
        }
    }

    private static bool SameRules(IReadOnlyList<GameProfileRule> a, IReadOnlyList<GameProfileRule> b)
    {
        if (a.Count != b.Count) return false;
        for (var i = 0; i < a.Count; i++)
            if (!a[i].Executable.Equals(b[i].Executable, StringComparison.OrdinalIgnoreCase) || a[i].Mode != b[i].Mode)
                return false;
        return true;
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (Width < 500 || Height < 400) return;
        const int gap = 14;
        const int topHeight = 148;
        var lowerY = topHeight + gap;
        var lowerHeight = Math.Max(300, Height - lowerY);
        var leftWidth = Math.Max(430, (int)(Width * 0.58));
        var rightWidth = Width - leftWidth - gap;
        _energyCard.SetBounds(0, 0, Width, topHeight);
        _gamesCard.SetBounds(0, lowerY, leftWidth, lowerHeight);
        _trayCard.SetBounds(leftWidth + gap, lowerY, rightWidth, lowerHeight);

        _energyTitle.SetBounds(20, 14, 360, 24);
        _energyDesc.SetBounds(20, 38, Math.Max(140, Width - 430), 22);
        _enabledToggle.SetBounds(Width - 72, 11, 52, 28);
        _powerStatus.SetBounds(Math.Max(360, Width - 390), 39, 370, 22);
        _acLabel.SetBounds(20, 82, 160, 18);
        _acCombo.SetBounds(20, 102, Math.Min(250, (Width - 80) / 3), 32);
        _batteryLabel.SetBounds(294, 82, 160, 18);
        _batteryCombo.SetBounds(294, 102, Math.Min(250, (Width - 80) / 3), 32);

        _gamesTitle.SetBounds(20, 14, 260, 24);
        _gamesDesc.SetBounds(20, 38, Math.Max(100, leftWidth - 40), 20);
        _newModeCombo.SetBounds(20, 66, 150, 32);
        _addGameButton.SetBounds(180, 64, 160, 36);
        _ruleList.SetBounds(14, 112, Math.Max(100, leftWidth - 28), Math.Max(80, lowerHeight - 128));

        var r = rightWidth;
        _trayTitle.SetBounds(20, 14, r - 40, 24);
        _trayLabel.SetBounds(20, 50, r - 100, 24);
        _trayToggle.SetBounds(r - 72, 45, 52, 28);
        _trayHint.SetBounds(20, 76, r - 40, 30);
        _sep1.SetBounds(20, 111, r - 40, 1);
        _durationLabel.SetBounds(20, 122, r - 40, 24);
        _durationCombo.SetBounds(20, 146, r - 40, 32);
        _durationHint.SetBounds(20, 183, r - 40, 32);
        _sep2.SetBounds(20, 220, r - 40, 1);
        _quickTitle.SetBounds(20, 232, r - 40, 18);
        var innerWidth = r - 40;
        const int buttonGap = 6;
        var quickWidth = Math.Max(48, (innerWidth - buttonGap * 3) / 4);
        for (var i = 0; i < _quickButtons.Count; i++)
            _quickButtons[i].SetBounds(20 + i * (quickWidth + buttonGap), 252, quickWidth, 32);
        _cancelTemporaryButton.SetBounds(20, 290, innerWidth, 32);
        _tempStatus.SetBounds(20, 330, innerWidth, Math.Max(32, lowerHeight - 346));
    }
}
