using Aorus15GThermal.Core;
using Aorus15GThermal.UI;

namespace Aorus15GThermal.Views;

public sealed class QuickSettingsView : UserControl
{
    private readonly MainForm _host;
    private readonly CardPanel _brightnessCard;
    private readonly CardPanel _volumeCard;
    private readonly CardPanel _osdCard;
    private readonly Label _brightnessGlyph;
    private readonly Label _brightnessTitle;
    private readonly Label _brightnessSubtitle;
    private readonly Label _brightnessValue;
    private readonly Label _brightnessMin;
    private readonly Label _brightnessMid;
    private readonly Label _brightnessMax;
    private readonly Label _brightnessHint;
    private readonly Label _brightnessStatus;
    private readonly SlimSlider _brightnessSlider;
    private readonly ThemedButton _brightnessDown;
    private readonly ThemedButton _brightnessUp;
    private readonly Label _volumeGlyph;
    private readonly Label _volumeTitle;
    private readonly Label _volumeSubtitle;
    private readonly Label _volumeValue;
    private readonly Label _volumeMin;
    private readonly Label _volumeMid;
    private readonly Label _volumeMax;
    private readonly Label _volumeHint;
    private readonly Label _volumeStatus;
    private readonly SlimSlider _volumeSlider;
    private readonly ThemedButton _volumeDown;
    private readonly ThemedButton _volumeUp;
    private readonly ThemedButton _muteButton;
    private readonly Label _osdTitle;
    private readonly Label _osdHint;
    private readonly Label _osdNote;
    private readonly ThemedButton _testBrightnessButton;
    private readonly ThemedButton _testVolumeButton;
    private bool _syncing;

    public QuickSettingsView(MainForm host)
    {
        _host = host;
        BackColor = Theme.Bg;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);

        _brightnessCard = new CardPanel { BackColor = Theme.Card };
        _brightnessGlyph = CardLabel("☀", Theme.SymbolFont(25f), Theme.Amber);
        _brightnessTitle = CardLabel("BRILLO DE PANTALLA", Theme.Font(10.5f, FontStyle.Bold), Theme.Text);
        _brightnessSubtitle = CardLabel("Brillo del panel interno", Theme.Font(8.4f), Theme.Muted);
        _brightnessValue = CardLabel("—", Theme.Font(30f, FontStyle.Bold), Theme.Text);
        _brightnessValue.TextAlign = ContentAlignment.MiddleRight;
        _brightnessMin = CardLabel("0 %", Theme.Font(8f), Theme.Faint);
        _brightnessMid = CardLabel("Cada 10 %", Theme.Font(8f), Theme.Faint);
        _brightnessMid.TextAlign = ContentAlignment.MiddleCenter;
        _brightnessMax = CardLabel("100 %", Theme.Font(8f), Theme.Faint);
        _brightnessMax.TextAlign = ContentAlignment.MiddleRight;
        _brightnessHint = CardLabel(
            "Arrastra el control o pulsa los botones. Las teclas de brillo del portátil también cambian el panel y muestran el mismo indicador.",
            Theme.Font(8.25f), Theme.Muted);
        _brightnessStatus = CardLabel("Comprobando brillo…", Theme.Font(8.2f), Theme.Muted);
        _brightnessSlider = new SlimSlider
        {
            Minimum = 0, Maximum = 100, Step = 5, Value = 60,
            AccentColor = Theme.Amber, BackColor = Theme.Card
        };
        _brightnessSlider.ValueChanged += (_, _) =>
        {
            if (_syncing) return;
            _brightnessValue.Text = $"{_brightnessSlider.Value} %";
            _brightnessValue.ForeColor = Theme.Text;
        };
        _brightnessSlider.ValueCommitted += async (_, _) =>
        {
            if (!_syncing) await _host.SetBrightnessAsync(_brightnessSlider.Value);
        };
        _brightnessDown = MakeButton("− 10 %", ButtonKind.Secondary);
        _brightnessDown.Click += async (_, _) => await _host.StepBrightnessAsync(-QuickControlMath.BrightnessStep);
        _brightnessUp = MakeButton("+ 10 %", ButtonKind.Primary);
        _brightnessUp.Click += async (_, _) => await _host.StepBrightnessAsync(QuickControlMath.BrightnessStep);
        _brightnessCard.Controls.AddRange(new Control[]
        {
            _brightnessGlyph, _brightnessTitle, _brightnessSubtitle, _brightnessValue,
            _brightnessSlider, _brightnessMin, _brightnessMid, _brightnessMax,
            _brightnessHint, _brightnessDown, _brightnessUp, _brightnessStatus
        });

        _volumeCard = new CardPanel { BackColor = Theme.Card };
        _volumeGlyph = CardLabel("♪", Theme.SymbolFont(25f), Theme.Accent);
        _volumeTitle = CardLabel("VOLUMEN", Theme.Font(10.5f, FontStyle.Bold), Theme.Text);
        _volumeSubtitle = CardLabel("Salida de audio predeterminada", Theme.Font(8.4f), Theme.Muted);
        _volumeValue = CardLabel("—", Theme.Font(30f, FontStyle.Bold), Theme.Text);
        _volumeValue.TextAlign = ContentAlignment.MiddleRight;
        _volumeMin = CardLabel("0 %", Theme.Font(8f), Theme.Faint);
        _volumeMid = CardLabel("Cada 5 %", Theme.Font(8f), Theme.Faint);
        _volumeMid.TextAlign = ContentAlignment.MiddleCenter;
        _volumeMax = CardLabel("100 %", Theme.Font(8f), Theme.Faint);
        _volumeMax.TextAlign = ContentAlignment.MiddleRight;
        _volumeHint = CardLabel(
            "Las teclas de volumen de Windows cambian la salida y muestran el indicador. Al subir o bajar el volumen se quita el silencio.",
            Theme.Font(8.25f), Theme.Muted);
        _volumeStatus = CardLabel("Comprobando volumen…", Theme.Font(8.2f), Theme.Muted);
        _volumeSlider = new SlimSlider
        {
            Minimum = 0, Maximum = 100, Step = 5, Value = 50,
            AccentColor = Theme.Accent, BackColor = Theme.Card
        };
        _volumeSlider.ValueChanged += (_, _) =>
        {
            if (_syncing) return;
            _volumeValue.Text = $"{_volumeSlider.Value} %";
            _volumeValue.ForeColor = Theme.Text;
        };
        _volumeSlider.ValueCommitted += (_, _) =>
        {
            if (!_syncing) _host.SetVolumePercent(_volumeSlider.Value);
        };
        _volumeDown = MakeButton("− 5 %", ButtonKind.Secondary);
        _volumeDown.Click += (_, _) => _host.StepVolume(-QuickControlMath.VolumeStep);
        _volumeUp = MakeButton("+ 5 %", ButtonKind.Primary);
        _volumeUp.Click += (_, _) => _host.StepVolume(QuickControlMath.VolumeStep);
        _muteButton = MakeButton("Silenciar", ButtonKind.Secondary);
        _muteButton.Click += (_, _) => _host.SetVolumeMuted(!_host.IsVolumeMuted);
        _volumeCard.Controls.AddRange(new Control[]
        {
            _volumeGlyph, _volumeTitle, _volumeSubtitle, _volumeValue,
            _volumeSlider, _volumeMin, _volumeMid, _volumeMax,
            _volumeHint, _volumeDown, _volumeUp, _muteButton, _volumeStatus
        });

        _osdCard = new CardPanel { BackColor = Theme.Card };
        _osdTitle = CardLabel("INDICADORES EN PANTALLA (OSD)", Theme.Font(10.5f, FontStyle.Bold), Theme.Text);
        _osdHint = CardLabel(
            "El brillo y el volumen muestran un indicador temporal arriba en el centro. No aparece en la barra de tareas, no se queda encima de forma permanente y no roba el foco a la ventana activa.",
            Theme.Font(8.4f), Theme.Muted);
        _osdNote = CardLabel(
            "Los botones de prueba muestran el indicador sin modificar el brillo ni el volumen del equipo. Las teclas de brillo del portátil se atienden mientras la app esté abierta.",
            Theme.Font(8.2f), Theme.Faint);
        _testBrightnessButton = MakeButton("Probar indicador de brillo", ButtonKind.Secondary);
        _testBrightnessButton.Click += (_, _) => _host.ShowBrightnessOsdPreview();
        _testVolumeButton = MakeButton("Probar indicador de volumen", ButtonKind.Secondary);
        _testVolumeButton.Click += (_, _) => _host.ShowVolumeOsdPreview();
        _osdCard.Controls.AddRange(new Control[]
        {
            _osdTitle, _osdHint, _testBrightnessButton, _testVolumeButton, _osdNote
        });

        Controls.AddRange(new Control[] { _brightnessCard, _volumeCard, _osdCard });
        RefreshView();
    }

    private static Label CardLabel(string text, Font font, Color color) => new()
    {
        Text = text,
        Font = font,
        ForeColor = color,
        BackColor = Theme.Card,
        AutoEllipsis = true
    };

    private static ThemedButton MakeButton(string text, ButtonKind kind) => new()
    {
        Text = text,
        Kind = kind,
        Font = Theme.Font(8.4f, FontStyle.Bold),
        CornerRadius = 9,
        SurfaceColor = Theme.Card,
        Height = 38
    };

    public async void OnActivated()
    {
        await _host.RefreshQuickSettingsAsync();
        if (!IsDisposed) RefreshView();
    }

    public void RefreshView()
    {
        if (IsDisposed) return;
        var demo = _host.IsDemo;
        var brightnessAvailable = _host.IsBrightnessAvailable;
        var volumeAvailable = _host.IsVolumeAvailable;
        var muted = _host.IsVolumeMuted;

        _syncing = true;
        _brightnessSlider.Value = brightnessAvailable
            ? QuickControlMath.ClampPercent(_host.BrightnessPercent)
            : 60;
        _volumeSlider.Value = volumeAvailable
            ? QuickControlMath.ClampPercent(_host.VolumePercent)
            : 50;
        _syncing = false;

        _brightnessSlider.Enabled = brightnessAvailable;
        _brightnessDown.Enabled = brightnessAvailable;
        _brightnessUp.Enabled = brightnessAvailable;
        if (brightnessAvailable)
        {
            _brightnessValue.Text = $"{_host.BrightnessPercent} %";
            _brightnessValue.ForeColor = Theme.Text;
            _brightnessStatus.Text = "Control disponible: " + _host.BrightnessSourceDescription + ".";
            _brightnessStatus.ForeColor = Theme.Muted;
        }
        else
        {
            _brightnessValue.Text = "—";
            _brightnessValue.ForeColor = Theme.Faint;
            _brightnessStatus.Text = demo
                ? "Modo demo: no se modifica el brillo del equipo."
                : "El brillo de pantalla no está disponible en este equipo.";
            _brightnessStatus.ForeColor = demo ? Theme.Amber : Theme.Muted;
        }

        _volumeSlider.Enabled = volumeAvailable;
        _volumeDown.Enabled = volumeAvailable;
        _volumeUp.Enabled = volumeAvailable;
        _muteButton.Enabled = volumeAvailable;
        if (volumeAvailable)
        {
            _volumeValue.Text = muted ? "Silenciado" : $"{_host.VolumePercent} %";
            _volumeValue.ForeColor = muted ? Theme.Red : Theme.Text;
            _volumeStatus.Text = "Control disponible: Core Audio, salida predeterminada.";
            _volumeStatus.ForeColor = Theme.Muted;
            _muteButton.Text = muted ? "Quitar silencio" : "Silenciar";
            _muteButton.Kind = muted ? ButtonKind.Danger : ButtonKind.Secondary;
            _muteButton.Invalidate();
        }
        else
        {
            _volumeValue.Text = "—";
            _volumeValue.ForeColor = Theme.Faint;
            _volumeStatus.Text = demo
                ? "Modo demo: no se modifica el volumen del equipo."
                : "No se encontró una salida de audio disponible.";
            _volumeStatus.ForeColor = demo ? Theme.Amber : Theme.Muted;
            _muteButton.Text = "Silenciar";
            _muteButton.Kind = ButtonKind.Secondary;
            _muteButton.Invalidate();
        }
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (Width < 500 || Height < 400) return;
        const int gap = 16;
        var topHeight = Math.Clamp((int)(Height * 0.53f), 300, 360);
        var cardWidth = (Width - gap) / 2;
        var rightX = cardWidth + gap;
        _brightnessCard.SetBounds(0, 0, cardWidth, topHeight);
        _volumeCard.SetBounds(rightX, 0, cardWidth, topHeight);
        var osdY = topHeight + gap;
        var osdHeight = Math.Max(150, Height - osdY);
        _osdCard.SetBounds(0, osdY, Width, osdHeight);

        LayoutBrightnessCard(cardWidth, topHeight);
        LayoutVolumeCard(cardWidth, topHeight);
        LayoutOsdCard(Width, osdHeight);
    }

    private void LayoutBrightnessCard(int width, int height)
    {
        _brightnessGlyph.SetBounds(18, 13, 40, 42);
        _brightnessTitle.SetBounds(64, 17, width - 64 - 170, 24);
        _brightnessSubtitle.SetBounds(64, 42, width - 64 - 170, 20);
        _brightnessValue.SetBounds(width - 174, 6, 154, 52);
        _brightnessSlider.SetBounds(20, 94, width - 40, 34);
        _brightnessMin.SetBounds(20, 130, 60, 18);
        _brightnessMid.SetBounds(width / 2 - 80, 130, 160, 18);
        _brightnessMax.SetBounds(width - 80, 130, 60, 18);
        _brightnessHint.SetBounds(20, 160, width - 40, 34);

        var half = (width - 40 - 10) / 2;
        var buttonY = height - 106;
        _brightnessDown.SetBounds(20, buttonY, half, 38);
        _brightnessUp.SetBounds(30 + half, buttonY, half, 38);
        _brightnessStatus.SetBounds(20, height - 52, width - 40, 34);
    }

    private void LayoutVolumeCard(int width, int height)
    {
        _volumeGlyph.SetBounds(18, 13, 40, 42);
        _volumeTitle.SetBounds(64, 17, width - 64 - 170, 24);
        _volumeSubtitle.SetBounds(64, 42, width - 64 - 170, 20);
        _volumeValue.SetBounds(width - 174, 6, 154, 52);
        _volumeSlider.SetBounds(20, 94, width - 40, 34);
        _volumeMin.SetBounds(20, 130, 60, 18);
        _volumeMid.SetBounds(width / 2 - 80, 130, 160, 18);
        _volumeMax.SetBounds(width - 80, 130, 60, 18);
        _volumeHint.SetBounds(20, 160, width - 40, 34);

        var third = (width - 40 - 20) / 3;
        var buttonY = height - 106;
        _volumeDown.SetBounds(20, buttonY, third, 38);
        _volumeUp.SetBounds(30 + third, buttonY, third, 38);
        _muteButton.SetBounds(40 + third * 2, buttonY, third, 38);
        _volumeStatus.SetBounds(20, height - 52, width - 40, 34);
    }

    private void LayoutOsdCard(int width, int height)
    {
        _osdTitle.SetBounds(20, 14, width - 40, 24);
        _osdHint.SetBounds(20, 44, width - 40, 38);
        _testBrightnessButton.SetBounds(20, 92, 240, 40);
        _testVolumeButton.SetBounds(270, 92, 250, 40);
        _osdNote.SetBounds(20, 142, width - 40, 38);
    }
}
