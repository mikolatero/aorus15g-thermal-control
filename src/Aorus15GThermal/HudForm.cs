using System.Drawing.Drawing2D;
using System.Drawing.Text;
using Aorus15GThermal.Core;
using Aorus15GThermal.UI;

namespace Aorus15GThermal;

/// <summary>
/// HUD compacto siempre encima. No aparece en la barra de tareas ni roba el
/// foco al mostrarse. Se arrastra con el botón izquierdo, se abre la ventana
/// principal con doble clic y el botón derecho muestra el menú de perfiles.
/// </summary>
public sealed class HudForm : Form
{
    private readonly MainForm _host;
    private readonly System.Windows.Forms.Timer _timer;
    private readonly ContextMenuStrip _menu;
    private readonly Dictionary<FanMode, ToolStripMenuItem> _modeItems = new();
    private readonly ToolStripMenuItem _hideItem;
    private readonly Font _labelFont;
    private readonly Font _tempFont;
    private readonly Font _profileFont;
    private readonly Font _smallFont;
    private readonly Font _closeFont;
    private bool _dragging;
    private Point _dragOffset;
    private bool _allowClose;

    public HudForm(MainForm host)
    {
        _host = host;
        Text = "AORUS 15G · HUD";
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        Size = new Size(420, 84);
        BackColor = Theme.Card;
        DoubleBuffered = true;
        AutoScaleMode = AutoScaleMode.None;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

        _labelFont = Theme.Font(7.5f, FontStyle.Bold);
        _tempFont = Theme.Font(18f, FontStyle.Bold);
        _profileFont = Theme.Font(11.5f, FontStyle.Bold);
        _smallFont = Theme.Font(8.25f);
        _closeFont = Theme.Font(12f, FontStyle.Bold);

        var area = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1280, 720);
        Location = new Point(area.Right - Width - 18, area.Top + 18);

        _menu = new ContextMenuStrip
        {
            ShowImageMargin = false,
            ShowCheckMargin = true,
            Renderer = new DarkMenuRenderer()
        };
        var open = new ToolStripMenuItem("Abrir ventana principal");
        open.Click += (_, _) => _host.ShowMainWindow();
        _menu.Items.Add(open);
        _menu.Items.Add(new ToolStripSeparator());
        foreach (var mode in new[] { FanMode.Normal, FanMode.Quiet, FanMode.Gaming, FanMode.Turbo, FanMode.Curve })
        {
            var captured = mode;
            var item = new ToolStripMenuItem(FanModes.Label(mode));
            item.Click += async (_, _) => await _host.ApplyFanModeAsync(captured);
            _modeItems[mode] = item;
            _menu.Items.Add(item);
        }
        _menu.Items.Add(new ToolStripSeparator());
        _hideItem = new ToolStripMenuItem("Ocultar HUD");
        _hideItem.Click += (_, _) => _host.SetHudEnabled(false);
        _menu.Items.Add(_hideItem);
        _menu.Opening += (_, _) => UpdateMenuState();
        ContextMenuStrip = _menu;

        _timer = new System.Windows.Forms.Timer { Interval = 500 };
        _timer.Tick += (_, _) => { if (Visible) Invalidate(); };
        _timer.Start();
        _hideItem.Click += (_, _) => _host.ShowToast("HUD oculto. Puedes volver a mostrarlo desde la bandeja o en Sistema.", LogLevel.Info);
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x00000080; // WS_EX_TOOLWINDOW: no aparece en Alt+Tab.
            return cp;
        }
    }

    public void ShowHud()
    {
        if (IsDisposed) return;
        if (!Visible) Show();
        TopMost = true;
        BringToFront();
        Invalidate();
    }

    public void HideHud()
    {
        if (!IsDisposed) Hide();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (Width > 2 && Height > 2) Theme.SetRegion(this, 18);
        Invalidate();
    }

    private void UpdateMenuState()
    {
        var state = _host.Controller.State;
        var blocked = state.ThermalTestActive || state.CurveCalibrationActive;
        foreach (var pair in _modeItems)
        {
            pair.Value.Enabled = !blocked;
            pair.Value.Checked = !state.HotkeyOverride && !blocked && state.Mode == pair.Key;
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Right)
        {
            _menu.Show(Cursor.Position);
            return;
        }
        if (e.Button != MouseButtons.Left) return;
        if (CloseRect.Contains(e.Location))
        {
            _host.SetHudEnabled(false);
            return;
        }
        _dragging = true;
        _dragOffset = new Point(e.X, e.Y);
        Capture = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!_dragging) return;
        Location = new Point(Cursor.Position.X - _dragOffset.X, Cursor.Position.Y - _dragOffset.Y);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button == MouseButtons.Left)
        {
            _dragging = false;
            Capture = false;
        }
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        if (e.Button == MouseButtons.Left && !CloseRect.Contains(e.Location))
            _host.ShowMainWindow();
    }

    private RectangleF CloseRect => new(Width - 31, 7, 22, 22);

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.Clear(Theme.Card);
        Theme.DrawCard(g, new RectangleF(0, 0, Width - 1, Height - 1), Theme.Card, Theme.Border, 18);

        var frame = _host.Controller.Snapshot?.Frame;
        var state = _host.Controller.State;
        var cpu = frame?.CpuTemp is double cpuTemp ? $"{cpuTemp:0.0}°" : "—";
        var gpu = frame?.GpuTemp is double gpuTemp ? $"{gpuTemp:0.0}°" : "—";
        var profile = ProfileLabel(state);
        var profileColor = ProfileColor(state);
        var output = !(state.FirmwareAvailable || _host.IsDemo) ? "—" :
            state.EffectivePercent is int pct ? $"{pct} %" :
            state.Mode is FanMode.Normal or FanMode.Quiet or FanMode.Gaming ? "Auto" : "—";
        var fan1 = frame?.Fan1Rpm is double f1 ? $"{f1:0}" : "—";
        var fan2 = frame?.Fan2Rpm is double f2 ? $"{f2:0}" : "—";

        using var labelBrush = new SolidBrush(Theme.Muted);
        using var textBrush = new SolidBrush(Theme.Text);
        using var accentBrush = new SolidBrush(Theme.Accent);
        using var purpleBrush = new SolidBrush(Theme.Purple);
        using var fmt = new StringFormat { LineAlignment = StringAlignment.Near, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };

        g.DrawString("CPU", _labelFont, labelBrush, 18, 9, fmt);
        g.DrawString(cpu, _tempFont, accentBrush, 18, 21, fmt);
        g.DrawString("GPU", _labelFont, labelBrush, 126, 9, fmt);
        g.DrawString(gpu, _tempFont, purpleBrush, 126, 21, fmt);
        using (var separator = new Pen(Theme.BorderSoft, 1f))
            g.DrawLine(separator, 224, 14, 224, 48);

        g.DrawString("PERFIL", _labelFont, labelBrush, 238, 9, fmt);
        using var profileBrush = new SolidBrush(profileColor);
        g.DrawString(profile, _profileFont, profileBrush, 238, 23, fmt);
        g.DrawString($"Salida {output}  ·  V1 {fan1}  ·  V2 {fan2} RPM", _smallFont, textBrush, 18, 57, fmt);

        var close = CloseRect;
        using var closeBrush = new SolidBrush(Theme.Faint);
        using var closeFormat = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString("×", _closeFont, closeBrush, close, closeFormat);
    }

    private static string ProfileLabel(ThermalState state)
    {
        if (!state.FirmwareAvailable) return "Sin WMI";
        if (state.CurveCalibrationActive) return "Calibrando";
        if (state.HotkeyOverride) return "Máximo F1";
        if (state.GuardActive) return "Guardián";
        if (state.CurveFallback) return "Respaldo Normal";
        return FanModes.Label(state.Mode);
    }

    private static Color ProfileColor(ThermalState state)
    {
        if (!state.FirmwareAvailable) return Theme.Red;
        if (state.CurveCalibrationActive || state.HotkeyOverride || state.GuardActive || state.CurveFallback)
            return Theme.Amber;
        return Theme.Text;
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!_allowClose && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
            _host.SetHudEnabled(false);
            return;
        }
        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _allowClose = true;
            _timer.Stop();
            _timer.Dispose();
            _menu.Dispose();
            _labelFont.Dispose();
            _tempFont.Dispose();
            _profileFont.Dispose();
            _smallFont.Dispose();
            _closeFont.Dispose();
        }
        base.Dispose(disposing);
    }
}
