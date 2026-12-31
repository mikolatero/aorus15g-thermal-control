using Aorus15GThermal.Core;
using Aorus15GThermal.UI;

namespace Aorus15GThermal.Views;

public sealed class FansView : UserControl
{
    private readonly MainForm _host;
    private readonly List<ModeTile> _tiles = new();
    private readonly CardPanel _controlCard;
    private readonly Label _controlTitle;
    private readonly Label _controlDesc;
    private readonly Label _percentCaption;
    private readonly Label _percentLabel;
    private readonly Label _sliderMin;
    private readonly Label _sliderMid;
    private readonly Label _sliderMax;
    private readonly Label _infoLabel;
    private readonly SlimSlider _slider;
    private readonly ThemedButton _applyButton;
    private FanMode? _pendingMode;
    private FanMode? _shownTarget;
    private FanMode? _currentControlMode;
    private bool _requesting;

    public FansView(MainForm host)
    {
        _host = host;
        BackColor = Theme.Bg;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);

        var style = new Dictionary<FanMode, (Color Color, string Glyph)>
        {
            [FanMode.Normal] = (Theme.Accent, "⟳"),
            [FanMode.Quiet] = (Theme.Green, "☾"),
            [FanMode.Gaming] = (Theme.Amber, "⚡"),
            [FanMode.Turbo] = (Theme.Red, "▲"),
            [FanMode.Fixed] = (Theme.Accent, "⇅"),
            [FanMode.CappedAuto] = (Theme.Purple, "⤒")
        };
        foreach (var mode in FanModes.Selectable)
        {
            var tile = new ModeTile
            {
                Mode = mode,
                AccentColor = style[mode].Color,
                Glyph = style[mode].Glyph,
                Text = FanModes.Label(mode)
            };
            tile.Click += async (_, _) => await HandleTileAsync(tile.Mode);
            _tiles.Add(tile);
            Controls.Add(tile);
        }

        _controlCard = new CardPanel { BackColor = Theme.Card };
        _controlTitle = CardLabel("Control de velocidad", Theme.Font(13f, FontStyle.Bold), Theme.Text);
        _controlDesc = CardLabel("Elige Manual o Auto limitado para ajustar la velocidad.", Theme.Font(9f), Theme.Muted);
        _percentCaption = CardLabel("AJUSTE", Theme.Font(8f, FontStyle.Bold), Theme.Muted);
        _percentCaption.TextAlign = ContentAlignment.MiddleRight;
        _percentLabel = CardLabel("—", Theme.Font(34f, FontStyle.Bold), Theme.Faint);
        _percentLabel.TextAlign = ContentAlignment.MiddleRight;
        _sliderMin = CardLabel("30 %", Theme.Font(8f), Theme.Muted);
        _sliderMid = CardLabel("Pasos de 5 %", Theme.Font(8f), Theme.Faint);
        _sliderMid.TextAlign = ContentAlignment.MiddleCenter;
        _sliderMax = CardLabel("100 %", Theme.Font(8f), Theme.Muted);
        _sliderMax.TextAlign = ContentAlignment.MiddleRight;
        _infoLabel = CardLabel(string.Empty, Theme.Font(8.5f), Theme.Muted);
        _slider = new SlimSlider { Minimum = 30, Maximum = 100, Step = 5, Value = 60, AccentColor = Theme.Accent };
        _slider.ValueChanged += (_, _) => UpdateDraftLabels();
        _applyButton = new ThemedButton { Text = "Aplicar", Kind = ButtonKind.Primary, Enabled = false };
        _applyButton.Click += async (_, _) => await HandleApplyAsync();
        _controlCard.Controls.AddRange(new Control[]
        {
            _controlTitle, _controlDesc, _percentCaption, _percentLabel, _slider,
            _sliderMin, _sliderMid, _sliderMax, _infoLabel, _applyButton
        });
        Controls.Add(_controlCard);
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

    public void UpdateState(ThermalState state)
    {
        if (IsDisposed) return;
        SyncControls(state);
    }

    private void SyncControls(ThermalState state)
    {
        if (_pendingMode is FanMode pending && state.Mode == pending) _pendingMode = null;
        var fwOk = state.FirmwareAvailable || _host.IsDemo;
        _currentControlMode = _pendingMode ?? (state.Mode is FanMode.Fixed or FanMode.CappedAuto ? state.Mode : null);

        foreach (var tile in _tiles)
        {
            tile.Selected = _pendingMode is FanMode selectedPending
                ? tile.Mode == selectedPending
                : state.HotkeyOverride
                    ? tile.Mode == FanMode.Turbo
                : _currentControlMode is FanMode active
                    ? tile.Mode == active
                    : tile.Mode == state.Mode;
            tile.Enabled = fwOk && !_requesting;
            tile.Invalidate();
        }

        if (_shownTarget != _currentControlMode)
        {
            _shownTarget = _currentControlMode;
            if (_currentControlMode is FanMode mode)
            {
                var settings = _host.Controller.SnapshotSettings();
                _slider.Value = mode == FanMode.Fixed ? settings.FixedPercent : settings.CappedAutoPercent;
            }
        }

        var adjustable = _currentControlMode is FanMode.Fixed or FanMode.CappedAuto;
        _slider.Enabled = adjustable && fwOk && !_requesting;
        _applyButton.Enabled = adjustable && fwOk && !_requesting;

        if (!fwOk)
        {
            _controlTitle.Text = "Firmware WMI no disponible";
            _controlDesc.Text = "No se pueden enviar órdenes a los ventiladores. Abre Diagnóstico para ver el estado de las clases GB_WMIACPI.";
            _infoLabel.Text = "Comprueba que el portátil es un AORUS 15G YC y que las clases WMI de Gigabyte están presentes.";
        }
        else if (_currentControlMode == FanMode.Fixed)
        {
            _controlTitle.Text = "Velocidad manual fija";
            _controlDesc.Text = "Fija ambos ventiladores entre el 30 % y el 100 %. El firmware mantiene la velocidad hasta que apliques otro perfil.";
            _infoLabel.Text = "La orden se envía al firmware solo al pulsar Aplicar. Cerrar la app restaura Normal si esa opción sigue activa.";
        }
        else if (_currentControlMode == FanMode.CappedAuto)
        {
            _controlTitle.Text = "Techo de velocidad automática";
            _controlDesc.Text = "La curva automática del firmware sigue activa, pero nunca supera el porcentaje elegido.";
            _infoLabel.Text = "La orden se envía al firmware solo al pulsar Aplicar.";
        }
        else if (state.HotkeyOverride)
        {
            _controlTitle.Text = "Máximo temporal activo (Fn+F1)";
            _controlDesc.Text = $"Los ventiladores están fijados al 100 %. Vuelve a pulsar Fn+F1 para regresar a {FanModes.Label(state.Mode)} o elige aquí otro perfil.";
            _infoLabel.Text = "El máximo de Fn+F1 es temporal: no cambia tus ajustes guardados y se cancela al seleccionar otro perfil.";
        }
        else if (state.GuardActive)
        {
            _controlTitle.Text = "Guardián térmico activo";
            _controlDesc.Text = $"Los ventiladores están forzados al 100 % porque se superó el umbral de {state.GuardThreshold} °C.";
            _infoLabel.Text = "Se reanudará el perfil seleccionado cuando la temperatura baje de forma sostenida.";
        }
        else if (state.Mode == FanMode.Curve)
        {
            _controlTitle.Text = "Mi curva está activa";
            _controlDesc.Text = "La velocidad la calcula esta aplicación según la temperatura. Ajusta la curva o el guardián en la pestaña Mi curva.";
            _infoLabel.Text = "Elige aquí otro perfil si quieres sustituir la curva personalizada.";
        }
        else
        {
            _controlTitle.Text = "Control de velocidad";
            _controlDesc.Text = "Elige un perfil automático o selecciona Manual / Auto limitado para ajustar la velocidad.";
            _infoLabel.Text = "Los perfiles Normal, Silencioso, Gaming y Turbo los gestiona directamente el firmware.";
        }
        _controlDesc.ForeColor = fwOk ? Theme.Muted : Theme.Amber;
        _infoLabel.ForeColor = fwOk ? Theme.Muted : Theme.Amber;
        UpdateDraftLabels();
    }

    private void UpdateDraftLabels()
    {
        var adjustable = _currentControlMode is FanMode.Fixed or FanMode.CappedAuto;
        _percentCaption.Text = adjustable ? "AJUSTE" : "SIN AJUSTE";
        _percentLabel.Text = adjustable ? $"{_slider.Value} %" : "—";
        _percentLabel.ForeColor = adjustable && _slider.Enabled ? Theme.Text : Theme.Faint;
        _applyButton.Text = _currentControlMode switch
        {
            FanMode.Fixed => $"Aplicar {_slider.Value} %",
            FanMode.CappedAuto => $"Aplicar techo {_slider.Value} %",
            _ => "Aplicar"
        };
    }

    private async Task HandleTileAsync(FanMode mode)
    {
        if (_requesting || _host.IsBusy) return;
        var state = _host.Controller.State;
        if (!(state.FirmwareAvailable || _host.IsDemo)) return;

        if (mode is FanMode.Fixed or FanMode.CappedAuto)
        {
            _pendingMode = mode;
            SyncControls(state);
            return;
        }

        _pendingMode = null;
        _requesting = true;
        SyncControls(state);
        try
        {
            await _host.ApplyFanModeAsync(mode);
        }
        finally
        {
            _requesting = false;
            SyncControls(_host.Controller.State);
        }
    }

    private async Task HandleApplyAsync()
    {
        if (_requesting || _host.IsBusy || _currentControlMode is not FanMode mode) return;
        if (mode is not (FanMode.Fixed or FanMode.CappedAuto)) return;
        var percent = _slider.Value;
        _requesting = true;
        SyncControls(_host.Controller.State);
        try
        {
            await _host.ApplyFanModeAsync(mode, percent);
        }
        finally
        {
            _pendingMode = null;
            _requesting = false;
            SyncControls(_host.Controller.State);
        }
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (Width < 320 || Height < 300) return;
        const int gap = 14;
        var compact = Height < 620;
        var tileHeight = compact ? 102 : 118;
        var rowGap = compact ? 10 : 14;
        var tileWidth = (Width - gap * 2) / 3;
        for (var i = 0; i < _tiles.Count; i++)
        {
            var col = i % 3;
            var row = i / 3;
            _tiles[i].SetBounds(col * (tileWidth + gap), row * (tileHeight + rowGap), tileWidth, tileHeight);
        }

        var cardY = tileHeight * 2 + rowGap + (compact ? 12 : 18);
        var cardHeight = Math.Max(230, Height - cardY);
        _controlCard.SetBounds(0, cardY, Width, cardHeight);
        var rightEdge = _controlCard.Width - 24;
        _controlTitle.SetBounds(24, 18, Math.Max(160, rightEdge - 220), 28);
        _controlDesc.SetBounds(24, 48, Math.Max(160, rightEdge - 230), 46);
        _percentCaption.SetBounds(rightEdge - 184, 17, 184, 18);
        _percentLabel.SetBounds(rightEdge - 204, 33, 204, 60);
        var sliderWidth = Math.Max(120, _controlCard.Width - 48 - 196);
        _slider.SetBounds(24, 108, sliderWidth, 34);
        _sliderMin.SetBounds(24, 146, 60, 18);
        _sliderMid.SetBounds(24, 146, Math.Max(80, sliderWidth), 18);
        _sliderMax.SetBounds(24 + sliderWidth - 60, 146, 60, 18);
        _infoLabel.SetBounds(24, _controlCard.Height - 52, Math.Max(120, _controlCard.Width - 24 - 210), 36);
        _applyButton.SetBounds(rightEdge - 178, 104, 178, 40);
    }
}
