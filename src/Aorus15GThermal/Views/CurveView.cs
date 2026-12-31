using Aorus15GThermal.Core;
using Aorus15GThermal.UI;

namespace Aorus15GThermal.Views;

public sealed class CurveView : UserControl
{
    private readonly MainForm _host;
    private readonly CardPanel _curveCard;
    private readonly CardPanel _rightCard;
    private readonly CurveEditor _editor;
    private readonly Label _curveTitle;
    private readonly Label _curveHint;
    private readonly Label _selectedLabel;
    private readonly ThemedButton _presetBalanced;
    private readonly ThemedButton _presetQuiet;
    private readonly ThemedButton _presetPerformance;
    private readonly ThemedButton _applyButton;
    private readonly Label _rightTitle;
    private readonly Panel _separator1;
    private readonly Panel _separator2;
    private readonly Label _guardTitle;
    private readonly Label _guardHint;
    private readonly Label _thresholdTitle;
    private readonly Label _thresholdValue;
    private readonly Label _thresholdRelease;
    private readonly ToggleSwitch _guardToggle;
    private readonly SlimSlider _guardSlider;
    private readonly Label _exitTitle;
    private readonly Label _exitHint;
    private readonly ToggleSwitch _exitToggle;
    private readonly Label _statusTitle;
    private readonly Label _statusText;
    private readonly System.Windows.Forms.Timer _saveTimer;
    private bool _syncing;
    private bool _calibrationLocked;

    public CurveView(MainForm host)
    {
        _host = host;
        BackColor = Theme.Bg;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);

        _curveCard = new CardPanel { BackColor = Theme.Card };
        _rightCard = new CardPanel { BackColor = Theme.Card };
        _curveTitle = LabelFor(_curveCard, "MI CURVA", Theme.Font(10.5f, FontStyle.Bold), Theme.Text);
        _curveHint = LabelFor(_curveCard,
            "Arrastra los puntos · clic: añadir · clic derecho: quitar",
            Theme.Font(8.25f), Theme.Muted);
        _editor = new CurveEditor();
        _editor.PointsChanged += (_, _) => OnEditorPointsChanged();
        _curveCard.Controls.Add(_editor);

        _presetBalanced = new ThemedButton { Text = "Equilibrio", Kind = ButtonKind.Soft, Font = Theme.Font(8.5f, FontStyle.Bold), CornerRadius = 9 };
        _presetQuiet = new ThemedButton { Text = "Silencio", Kind = ButtonKind.Ghost, Font = Theme.Font(8.5f, FontStyle.Bold), CornerRadius = 9 };
        _presetPerformance = new ThemedButton { Text = "Rendimiento", Kind = ButtonKind.Ghost, Font = Theme.Font(8.5f, FontStyle.Bold), CornerRadius = 9 };
        _presetBalanced.Click += (_, _) => _editor.SetPreset("Equilibrio");
        _presetQuiet.Click += (_, _) => _editor.SetPreset("Silencio");
        _presetPerformance.Click += (_, _) => _editor.SetPreset("Rendimiento");
        _curveCard.Controls.AddRange(new Control[] { _presetBalanced, _presetQuiet, _presetPerformance });
        _selectedLabel = LabelFor(_curveCard, string.Empty, Theme.Font(8.5f), Theme.Accent);
        _curveCard.Controls.AddRange(new Control[] { _curveTitle, _curveHint, _selectedLabel });

        _rightTitle = LabelFor(_rightCard, "GUARDIÁN Y ACCIONES", Theme.Font(10.5f, FontStyle.Bold), Theme.Text);
        _applyButton = new ThemedButton { Text = "Aplicar mi curva", Kind = ButtonKind.Primary, Font = Theme.Font(10.5f, FontStyle.Bold) };
        _applyButton.Click += async (_, _) => await HandleApplyAsync();
        _separator1 = new Panel { BackColor = Theme.BorderSoft, Height = 1 };
        _separator2 = new Panel { BackColor = Theme.BorderSoft, Height = 1 };
        _guardTitle = LabelFor(_rightCard, "Guardián térmico", Theme.Font(11f, FontStyle.Bold), Theme.Text);
        _guardHint = LabelFor(_rightCard,
            "Si CPU o GPU alcanzan el umbral durante 2 lecturas (4 s), fuerza el 100 % hasta que la temperatura baje 8 °C durante 10 lecturas.",
            Theme.Font(8.25f), Theme.Muted);
        _thresholdTitle = LabelFor(_rightCard, "Umbral de entrada", Theme.Font(9f, FontStyle.Bold), Theme.Text);
        _thresholdValue = LabelFor(_rightCard, "93 °C", Theme.Font(12f, FontStyle.Bold), Theme.Amber);
        _thresholdValue.TextAlign = ContentAlignment.MiddleRight;
        _thresholdRelease = LabelFor(_rightCard, string.Empty, Theme.Font(8f), Theme.Muted);
        _guardToggle = new ToggleSwitch { BackColor = Theme.Card, Checked = true };
        _guardToggle.CheckedChanged += (_, _) => OnGuardToggleChanged();
        _guardSlider = new SlimSlider { Minimum = 80, Maximum = 100, Step = 1, Value = 93, AccentColor = Theme.Amber, BackColor = Theme.Card };
        _guardSlider.ValueChanged += (_, _) => OnGuardSliderChanged();
        _exitTitle = LabelFor(_rightCard, "Restaurar Normal al cerrar", Theme.Font(11f, FontStyle.Bold), Theme.Text);
        _exitHint = LabelFor(_rightCard,
            "Recomendado. Al salir se devuelve el control al firmware para evitar que quede una velocidad fija aplicada.",
            Theme.Font(8.25f), Theme.Muted);
        _exitToggle = new ToggleSwitch { BackColor = Theme.Card, Checked = true };
        _exitToggle.CheckedChanged += (_, _) => OnExitToggleChanged();
        _statusTitle = LabelFor(_rightCard, "ESTADO DE LA CURVA", Theme.Font(8f, FontStyle.Bold), Theme.Muted);
        _statusText = LabelFor(_rightCard, "Aún no está activa tu curva.", Theme.Font(9f), Theme.Muted);
        _rightCard.Controls.AddRange(new Control[]
        {
            _rightTitle, _applyButton, _separator1, _guardTitle, _guardHint, _thresholdTitle,
            _thresholdValue, _thresholdRelease, _guardToggle, _guardSlider, _separator2,
            _exitTitle, _exitHint, _exitToggle, _statusTitle, _statusText
        });

        Controls.AddRange(new Control[] { _curveCard, _rightCard });

        var settings = host.Controller.SnapshotSettings();
        _syncing = true;
        _editor.SetPoints(settings.Curve);
        _guardToggle.Checked = settings.GuardEnabled;
        _guardSlider.Value = Math.Clamp(settings.GuardThreshold, _guardSlider.Minimum, _guardSlider.Maximum);
        _exitToggle.Checked = settings.RestoreNormalOnExit;
        _syncing = false;
        UpdateSelectedLabel();
        UpdateGuardLabels();

        _saveTimer = new System.Windows.Forms.Timer { Interval = 350 };
        _saveTimer.Tick += (_, _) =>
        {
            _saveTimer.Stop();
            _host.PersistSettings();
        };
        UpdateState(host.Controller.State);
    }

    private static Label LabelFor(Control parent, string text, Font font, Color color)
    {
        var label = new Label
        {
            Text = text,
            Font = font,
            ForeColor = color,
            BackColor = Theme.Card,
            AutoEllipsis = true,
            AutoSize = false
        };
        return label;
    }

    public void UpdateState(ThermalState state)
    {
        if (IsDisposed) return;
        var calibrating = state.CurveCalibrationActive;
        _calibrationLocked = calibrating;
        _editor.ReadOnly = calibrating;
        var loaded = _host.Controller.SnapshotSettings();
        var current = _editor.Points;
        var sameCurve = loaded.Curve.Count == current.Count &&
                        loaded.Curve.Zip(current).All(pair =>
                            pair.First.Temperature == pair.Second.Temperature &&
                            pair.First.Percent == pair.Second.Percent);
        if (!sameCurve)
        {
            _syncing = true;
            _editor.SetPoints(loaded.Curve);
            _syncing = false;
            UpdateSelectedLabel();
        }
        _syncing = true;
        if (_guardToggle.Checked != state.GuardEnabled) _guardToggle.Checked = state.GuardEnabled;
        if (_guardSlider.Value != state.GuardThreshold)
            _guardSlider.Value = Math.Clamp(state.GuardThreshold, _guardSlider.Minimum, _guardSlider.Maximum);
        _syncing = false;
        UpdateGuardLabels();

        var fwOk = state.FirmwareAvailable || _host.IsDemo;
        _presetBalanced.Enabled = !calibrating;
        _presetQuiet.Enabled = !calibrating;
        _presetPerformance.Enabled = !calibrating;
        _applyButton.Enabled = fwOk && !_host.IsBusy && !calibrating;
        _applyButton.Text = !fwOk ? "WMI no disponible" :
            calibrating ? "Calibración en curso…" :
            state.Mode == FanMode.Curve ? "Reaplicar mi curva" : "Aplicar mi curva";

        if (!fwOk)
        {
            _statusText.Text = "Firmware WMI no disponible.\nPuedes preparar la curva, pero no aplicarla hasta que vuelva la conexión.";
            _statusText.ForeColor = Theme.Red;
        }
        else if (calibrating)
        {
            _statusText.Text = "Calibración de curva en curso: la curva se actualizará y aplicará automáticamente al terminar.\n" +
                               "No se puede editar mientras dura.";
            _statusText.ForeColor = Theme.Amber;
        }
        else if (state.HotkeyOverride)
        {
            _statusText.Text = "Máximo temporal activo con Fn+F1: ventiladores al 100 %.\nVuelve a pulsar Fn+F1 para regresar al perfil anterior.";
            _statusText.ForeColor = Theme.Amber;
        }
        else if (state.GuardActive)
        {
            _statusText.Text = "Guardián térmico activo: ventiladores al 100 %.\nLa curva se reanudará cuando baje la temperatura.";
            _statusText.ForeColor = Theme.Amber;
        }
        else if (state.Mode == FanMode.Curve && state.CurveFallback)
        {
            _statusText.Text = "Curva en pausa por falta de temperatura fiable.\nEl firmware está en perfil Normal de forma temporal.";
            _statusText.ForeColor = Theme.Amber;
        }
        else if (state.Mode == FanMode.Curve)
        {
            var output = state.EffectivePercent is int pct ? $"{pct} %" : "—";
            _statusText.Text = $"Mi curva está activa · salida actual {output}.\nSube de inmediato y baja tras 4 lecturas estables (8 s).";
            _statusText.ForeColor = Theme.Green;
        }
        else
        {
            _statusText.Text = $"Perfil actual: {FanModes.Label(state.Mode)}.\nPulsa «Aplicar mi curva» para sustituirlo por tu curva.";
            _statusText.ForeColor = Theme.Muted;
        }
    }

    private void UpdateSelectedLabel()
    {
        var point = _editor.SelectedPoint;
        _selectedLabel.Text = point is null
            ? $"{_editor.Points.Count} / {FanMath.MaxCurvePoints} puntos"
            : $"Punto seleccionado: {point.Temperature} °C → {point.Percent} %   ·   {_editor.Points.Count} / {FanMath.MaxCurvePoints} puntos";
    }

    private void UpdateGuardLabels()
    {
        _thresholdValue.Text = $"{_guardSlider.Value} °C";
        _thresholdRelease.Text = $"Salida forzada al 100 % · liberación a {Math.Max(45, _guardSlider.Value - FanMath.GuardHysteresis)} °C";
        _guardToggle.Enabled = !_calibrationLocked;
        _guardSlider.Enabled = _guardToggle.Checked && !_calibrationLocked;
        var guardOn = _guardToggle.Checked && !_calibrationLocked;
        _thresholdValue.ForeColor = guardOn ? Theme.Amber : Theme.Faint;
        _thresholdRelease.ForeColor = guardOn ? Theme.Muted : Theme.Faint;
        _guardHint.ForeColor = guardOn ? Theme.Muted : Theme.Faint;
        _guardToggle.Invalidate();
        _guardSlider.Invalidate();
    }

    private void OnEditorPointsChanged()
    {
        _host.Controller.UpdateCurve(_editor.Points);
        UpdateSelectedLabel();
        ScheduleSave();
    }

    private void OnGuardToggleChanged()
    {
        if (_syncing) return;
        _host.Controller.UpdateGuard(_guardToggle.Checked, _guardSlider.Value);
        UpdateGuardLabels();
        ScheduleSave();
    }

    private void OnGuardSliderChanged()
    {
        if (_syncing) return;
        _host.Controller.UpdateGuard(_guardToggle.Checked, _guardSlider.Value);
        UpdateGuardLabels();
        ScheduleSave();
    }

    private void OnExitToggleChanged()
    {
        if (_syncing) return;
        _host.Controller.UpdateRestoreNormalOnExit(_exitToggle.Checked);
        ScheduleSave();
    }

    private void ScheduleSave()
    {
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    private async Task HandleApplyAsync()
    {
        if (_host.IsBusy) return;
        await _host.ApplyFanModeAsync(FanMode.Curve);
        UpdateState(_host.Controller.State);
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (Width < 500 || Height < 450) return;
        const int gap = 16;
        var leftWidth = Math.Clamp((int)(Width * 0.61), 500, Width - 345);
        var rightWidth = Width - leftWidth - gap;
        _curveCard.SetBounds(0, 0, leftWidth, Height);
        _rightCard.SetBounds(leftWidth + gap, 0, rightWidth, Height);

        _curveTitle.SetBounds(20, 15, 180, 24);
        _curveHint.SetBounds(20, 38, Math.Max(100, leftWidth - 40), 22);
        var presetWidth = 88;
        var presetGap = 6;
        var presetX = leftWidth - 20 - presetWidth * 3 - presetGap * 2;
        _presetBalanced.SetBounds(presetX, 13, presetWidth, 30);
        _presetQuiet.SetBounds(presetX + presetWidth + presetGap, 13, presetWidth, 30);
        _presetPerformance.SetBounds(presetX + (presetWidth + presetGap) * 2, 13, presetWidth, 30);
        _editor.SetBounds(10, 64, leftWidth - 20, Math.Max(180, Height - 110));
        _selectedLabel.SetBounds(20, Height - 34, Math.Max(100, leftWidth - 40), 22);

        var r = rightWidth;
        _rightTitle.SetBounds(20, 17, r - 40, 24);
        _applyButton.SetBounds(20, 52, r - 40, 42);
        _separator1.SetBounds(20, 112, r - 40, 1);
        _guardTitle.SetBounds(20, 128, r - 100, 24);
        _guardToggle.SetBounds(r - 72, 123, 52, 28);
        _guardHint.SetBounds(20, 158, r - 40, 48);
        _thresholdTitle.SetBounds(20, 212, r - 130, 22);
        _thresholdValue.SetBounds(r - 116, 205, 96, 30);
        _guardSlider.SetBounds(20, 238, r - 40, 34);
        _thresholdRelease.SetBounds(20, 274, r - 40, 20);
        _separator2.SetBounds(20, 304, r - 40, 1);
        _exitTitle.SetBounds(20, 320, r - 100, 24);
        _exitToggle.SetBounds(r - 72, 315, 52, 28);
        _exitHint.SetBounds(20, 350, r - 40, 48);
        _statusTitle.SetBounds(20, 414, r - 40, 18);
        _statusText.SetBounds(20, 437, r - 40, Math.Max(32, Height - 460));
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _saveTimer?.Dispose();
        base.Dispose(disposing);
    }
}
