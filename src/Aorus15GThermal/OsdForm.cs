using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using Aorus15GThermal.Core;
using Aorus15GThermal.UI;

namespace Aorus15GThermal;

public enum QuickSettingKind
{
    Brightness,
    Volume
}

/// <summary>
/// Indicador temporal de brillo o volumen. Es una ventana sin activación, sin
/// tarea y siempre encima; no roba el foco a la ventana que esté usando el usuario.
/// </summary>
public sealed class OsdForm : Form
{
    private readonly System.Windows.Forms.Timer _hideTimer;
    private QuickSettingKind _kind = QuickSettingKind.Brightness;
    private int _value;
    private bool _muted;

    public OsdForm()
    {
        Text = "AORUS 15G · Indicador";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        ClientSize = new Size(390, 92);
        BackColor = Theme.Card;
        DoubleBuffered = true;
        Opacity = 0.97;
        _hideTimer = new System.Windows.Forms.Timer { Interval = 1400 };
        _hideTimer.Tick += (_, _) =>
        {
            _hideTimer.Stop();
            Hide();
        };
    }

    public QuickSettingKind Kind => _kind;
    public int Value => _value;
    public bool Muted => _muted;

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x08000000 | 0x00000080 | 0x00000008; // NOACTIVATE | TOOLWINDOW | TOPMOST
            return cp;
        }
    }

    public void ShowBrightness(int percent) =>
        ShowValue(QuickSettingKind.Brightness, QuickControlMath.ClampPercent(percent), false);

    public void ShowVolume(int percent, bool muted) =>
        ShowValue(QuickSettingKind.Volume, QuickControlMath.ClampPercent(percent), muted);

    private void ShowValue(QuickSettingKind kind, int value, bool muted)
    {
        if (IsDisposed) return;
        _kind = kind;
        _value = value;
        _muted = muted;
        var area = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1366, 768);
        Location = new Point(area.Left + (area.Width - Width) / 2, area.Top + 34);
        if (!Visible) Show();
        if (!IsDisposed && Handle != IntPtr.Zero)
        {
            SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0,
                0x0001 | 0x0002 | 0x0010 | 0x0040);
        }
        Invalidate();
        _hideTimer.Stop();
        _hideTimer.Start();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (Width > 4 && Height > 4) Theme.SetRegion(this, 22);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        g.Clear(Theme.Card);
        Theme.FillRounded(g, new RectangleF(0, 0, Width, Height), 22, Theme.Card);
        Theme.DrawRounded(g, new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), 22, Theme.Border);

        var accent = _kind == QuickSettingKind.Brightness
            ? Theme.Amber
            : _muted ? Theme.Red : Theme.Accent;
        if (_kind == QuickSettingKind.Brightness) DrawSun(g, 38, Height / 2f, accent);
        else DrawSpeaker(g, 38, Height / 2f, accent, _muted);

        using (var titleFont = Theme.Font(8.2f, FontStyle.Bold))
        using (var titleBrush = new SolidBrush(Theme.Muted))
        {
            var title = _kind == QuickSettingKind.Brightness
                ? "BRILLO DE PANTALLA"
                : _muted ? "VOLUMEN · SILENCIADO" : "VOLUMEN";
            g.DrawString(title, titleFont, titleBrush, 72, 17);
        }

        var valueText = _kind == QuickSettingKind.Volume && _muted ? "Silenciado" : $"{_value} %";
        using (var valueFont = Theme.Font(_muted && _kind == QuickSettingKind.Volume ? 19f : 24f, FontStyle.Bold))
        using (var valueBrush = new SolidBrush(Theme.Text))
        using (var right = new StringFormat
               {
                   Alignment = StringAlignment.Far,
                   LineAlignment = StringAlignment.Center,
                   FormatFlags = StringFormatFlags.NoWrap
               })
        {
            g.DrawString(valueText, valueFont, valueBrush, new RectangleF(Width - 170, 10, 146, 42), right);
        }

        var track = new RectangleF(72, 60, Width - 72 - 24, 8);
        Theme.FillRounded(g, track, 4, Theme.Border);
        if (!(_kind == QuickSettingKind.Volume && _muted) && _value > 0)
        {
            var width = Math.Max(8f, (float)(track.Width * _value / 100.0));
            Theme.FillRounded(g, new RectangleF(track.X, track.Y, width, track.Height), 4, accent);
        }

        using var captionFont = Theme.Font(8f);
        using var captionBrush = new SolidBrush(Theme.Faint);
        var caption = _kind == QuickSettingKind.Brightness
            ? "Brillo del panel"
            : _muted ? "Audio silenciado" : "Salida de audio predeterminada";
        g.DrawString(caption, captionFont, captionBrush, 72, 73);
    }

    private static void DrawSun(Graphics g, float cx, float cy, Color color)
    {
        using var brush = new SolidBrush(color);
        using var pen = new Pen(color, 2.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.FillEllipse(brush, cx - 7.5f, cy - 7.5f, 15, 15);
        for (var i = 0; i < 8; i++)
        {
            var angle = i * MathF.PI / 4f;
            var x1 = cx + MathF.Cos(angle) * 13f;
            var y1 = cy + MathF.Sin(angle) * 13f;
            var x2 = cx + MathF.Cos(angle) * 18f;
            var y2 = cy + MathF.Sin(angle) * 18f;
            g.DrawLine(pen, x1, y1, x2, y2);
        }
    }

    private static void DrawSpeaker(Graphics g, float cx, float cy, Color color, bool muted)
    {
        using var brush = new SolidBrush(color);
        using var pen = new Pen(color, 2.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        var body = new PointF[]
        {
            new(cx - 18, cy - 5),
            new(cx - 11, cy - 5),
            new(cx - 2, cy - 13),
            new(cx - 2, cy + 13),
            new(cx - 11, cy + 5),
            new(cx - 18, cy + 5)
        };
        g.FillPolygon(brush, body);
        if (muted)
        {
            g.DrawLine(pen, cx + 4, cy - 7, cx + 16, cy + 7);
            g.DrawLine(pen, cx + 16, cy - 7, cx + 4, cy + 7);
        }
        else
        {
            g.DrawArc(pen, cx - 1, cy - 8, 15, 16, -55, 110);
            g.DrawArc(pen, cx - 1, cy - 14, 26, 28, -55, 110);
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
            return;
        }
        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _hideTimer.Stop();
            _hideTimer.Dispose();
        }
        base.Dispose(disposing);
    }

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(
        IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint flags);
}
