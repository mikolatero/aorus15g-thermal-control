using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Diagnostics.CodeAnalysis;
using Aorus15GThermal.Core;

namespace Aorus15GThermal.UI;

public enum ButtonKind
{
    Primary,
    Secondary,
    Ghost,
    Danger,
    Amber,
    Soft
}

public sealed class ThemedButton : Button
{
    private bool _hover;
    private bool _down;
    private Color _surfaceColor = Theme.Card;

    public ButtonKind Kind { get; set; } = ButtonKind.Primary;
    public int CornerRadius { get; set; } = 10;
    public Color AccentColor { get; set; } = Theme.Accent;
    public Color SurfaceColor
    {
        get => _surfaceColor;
        set
        {
            _surfaceColor = value;
            BackColor = value;
            Invalidate();
        }
    }

    public ThemedButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = _surfaceColor;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        UseMnemonic = false;
        Font = Theme.Font(10f, FontStyle.Bold);
        Cursor = Cursors.Hand;
        TabStop = true;
        SetStyle(ControlStyles.Selectable, true);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (Width > 2 && Height > 2) Theme.SetRegion(this, CornerRadius);
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        Cursor = Enabled ? Cursors.Hand : Cursors.Default;
        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        _hover = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hover = false;
        _down = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseDown(MouseEventArgs mevent)
    {
        _down = true;
        Invalidate();
        base.OnMouseDown(mevent);
    }

    protected override void OnMouseUp(MouseEventArgs mevent)
    {
        _down = false;
        Invalidate();
        base.OnMouseUp(mevent);
    }

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        Invalidate();
    }

    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs pevent)
    {
        var g = pevent.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        var rect = new RectangleF(0, 0, Width, Height);
        Theme.FillRounded(g, rect, CornerRadius, _surfaceColor);

        Color fill;
        Color text;
        Color? border = null;
        if (!Enabled)
        {
            fill = Kind is ButtonKind.Ghost ? Color.Transparent : Theme.CardAlt;
            text = Theme.Faint;
            border = Kind is ButtonKind.Ghost ? (Color?)null : Theme.BorderSoft;
        }
        else
        {
            switch (Kind)
            {
                case ButtonKind.Primary:
                    fill = _down ? Theme.Mix(AccentColor, Color.Black, 0.28) : _hover ? Theme.Mix(AccentColor, Color.White, 0.16) : AccentColor;
                    text = Theme.Bg;
                    break;
                case ButtonKind.Amber:
                    fill = _down ? Theme.Mix(Theme.Amber, Color.Black, 0.25) : _hover ? Theme.Mix(Theme.Amber, Color.White, 0.15) : Theme.Amber;
                    text = Theme.Bg;
                    break;
                case ButtonKind.Secondary:
                    fill = _down ? Theme.Mix(Theme.CardAlt, Color.Black, 0.2) : _hover ? Theme.CardHover : Theme.CardAlt;
                    text = Theme.Text;
                    border = Theme.Border;
                    break;
                case ButtonKind.Soft:
                    fill = Theme.Alpha(AccentColor, _hover ? 54 : 32);
                    text = AccentColor;
                    border = Theme.Alpha(AccentColor, 95);
                    break;
                case ButtonKind.Danger:
                    fill = _hover || _down ? Theme.Alpha(Theme.Red, 45) : Theme.Alpha(Theme.Red, 20);
                    text = Theme.Red;
                    border = Theme.Alpha(Theme.Red, 110);
                    break;
                default:
                    fill = _hover || _down ? Theme.Alpha(AccentColor, 24) : Color.Transparent;
                    text = _hover ? Theme.Text : Theme.Muted;
                    break;
            }
        }

        if (fill.A > 0) Theme.FillRounded(g, rect, CornerRadius, fill);
        if (border is Color bc) Theme.DrawRounded(g, new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), CornerRadius, bc);
        if (Focused && Enabled)
            Theme.DrawRounded(g, new RectangleF(3f, 3f, Width - 6f, Height - 6f), Math.Max(4, CornerRadius - 3), Theme.Alpha(text, 95), 1f);

        using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
        using var brush = new SolidBrush(text);
        g.DrawString(Text, Font, brush, rect, format);
    }
}

public sealed class NavButton : Button
{
    private bool _hover;
    public string Glyph { get; set; } = "•";
    public bool Selected { get; set; }

    public NavButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Sidebar;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        UseMnemonic = false;
        Font = Theme.Font(10.5f, FontStyle.Bold);
        Cursor = Cursors.Hand;
        TabStop = true;
        Height = 46;
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        _hover = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hover = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnPaint(PaintEventArgs pevent)
    {
        var g = pevent.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        using (var background = new SolidBrush(BackColor))
            g.FillRectangle(background, ClientRectangle);
        if (Selected || _hover)
        {
            var rect = new RectangleF(0, 0, Width, Height);
            Theme.FillRounded(g, rect, 11, Selected ? Theme.Alpha(Theme.Accent, 22) : Theme.Alpha(Theme.Text, 10));
            if (Selected)
                Theme.DrawRounded(g, new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), 11, Theme.Alpha(Theme.Accent, 45));
        }
        if (Selected)
        {
            using var brush = new SolidBrush(Theme.Accent);
            Theme.FillRounded(g, new RectangleF(0, 12, 3, Height - 24), 1.5f, Theme.Accent);
        }

        using var glyphFont = Theme.SymbolFont(12.5f);
        using var glyphBrush = new SolidBrush(Selected ? Theme.Accent : _hover ? Theme.Text : Theme.Muted);
        using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(Glyph, glyphFont, glyphBrush, new RectangleF(10, 0, 32, Height), sf);

        using var textBrush = new SolidBrush(Selected ? Theme.Text : _hover ? Theme.Text : Theme.Muted);
        using var tf = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
        g.DrawString(Text, Font, textBrush, new RectangleF(48, 0, Width - 58, Height), tf);
    }
}

public class CardPanel : Panel
{
    public int CornerRadius { get; set; } = 18;
    public Color FillColor { get; set; } = Theme.Card;
    public Color BorderColor { get; set; } = Theme.Border;

    public CardPanel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = FillColor;
    }

    protected override void OnResize(EventArgs eventargs)
    {
        base.OnResize(eventargs);
        if (Width > 2 && Height > 2) Theme.SetRegion(this, CornerRadius);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        Theme.FillRounded(e.Graphics, new RectangleF(0, 0, Width, Height), CornerRadius, FillColor);
        Theme.DrawRounded(e.Graphics, new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), CornerRadius, BorderColor);
    }
}

public sealed class ToggleSwitch : Control
{
    private bool _checked;
    public event EventHandler? CheckedChanged;

    public bool Checked
    {
        get => _checked;
        set
        {
            if (_checked == value) return;
            _checked = value;
            Invalidate();
            CheckedChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public ToggleSwitch()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
        BackColor = Theme.Card;
        Size = new Size(52, 28);
        Cursor = Cursors.Hand;
        TabStop = true;
    }

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        if (Enabled) Checked = !Checked;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
        {
            Checked = !Checked;
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var track = new RectangleF(2, (Height - 24) / 2f, Width - 4, 24);
        var trackColor = !Enabled ? Theme.CardAlt : _checked ? Theme.Accent : Theme.Border;
        Theme.FillRounded(g, track, 12, trackColor);
        if (!Enabled) Theme.DrawRounded(g, track, 12, Theme.BorderSoft);
        var knob = new RectangleF(_checked ? Width - 22 : 4, (Height - 20) / 2f, 20, 20);
        using var shadow = new SolidBrush(Color.FromArgb(65, 0, 0, 0));
        g.FillEllipse(shadow, knob.X, knob.Y + 1.5f, knob.Width, knob.Height);
        using var knobBrush = new SolidBrush(Enabled ? (_checked ? Theme.Bg : Theme.Text) : Theme.Muted);
        g.FillEllipse(knobBrush, knob);
        if (Focused && Enabled)
            using (var pen = new Pen(Theme.Alpha(Theme.Text, 110), 1f))
                g.DrawEllipse(pen, knob.X - 2, knob.Y - 2, knob.Width + 4, knob.Height + 4);
    }
}

public sealed class SlimSlider : Control
{
    private int _minimum = 30;
    private int _maximum = 100;
    private int _step = 5;
    private int _value = 60;
    private bool _dragging;
    private bool _hover;
    private bool _dragChanged;

    public event EventHandler? ValueChanged;
    public event EventHandler? ValueCommitted;
    public Color AccentColor { get; set; } = Theme.Accent;

    public int Minimum
    {
        get => _minimum;
        set { _minimum = value; _value = Math.Clamp(_value, _minimum, _maximum); Invalidate(); }
    }

    public int Maximum
    {
        get => _maximum;
        set { _maximum = Math.Max(value, _minimum + 1); _value = Math.Clamp(_value, _minimum, _maximum); Invalidate(); }
    }

    public int Step
    {
        get => _step;
        set { _step = Math.Max(1, value); Invalidate(); }
    }

    public int Value
    {
        get => _value;
        set
        {
            var clamped = Quantize(Math.Clamp(value, _minimum, _maximum));
            if (_value == clamped) return;
            _value = clamped;
            Invalidate();
            ValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public SlimSlider()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.Selectable, true);
        BackColor = Theme.Card;
        Height = 34;
        TabStop = true;
        Cursor = Cursors.Hand;
    }

    private int Quantize(int value) =>
        Math.Clamp((int)Math.Round((value - _minimum) / (double)_step, MidpointRounding.AwayFromZero) * _step + _minimum, _minimum, _maximum);

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        Cursor = Enabled ? Cursors.Hand : Cursors.Default;
        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        _hover = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hover = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (!Enabled || e.Button != MouseButtons.Left) return;
        Focus();
        _dragging = true;
        _dragChanged = false;
        Capture = true;
        SetFromX(e.X);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_dragging) SetFromX(e.X);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        _dragging = false;
        Capture = false;
        var changed = _dragChanged;
        _dragChanged = false;
        Invalidate();
        if (changed && Enabled) ValueCommitted?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (Enabled)
        {
            if (e.KeyCode is Keys.Left or Keys.Down) { SetFromKeyboard(_value - _step); e.Handled = true; }
            else if (e.KeyCode is Keys.Right or Keys.Up) { SetFromKeyboard(_value + _step); e.Handled = true; }
            else if (e.KeyCode == Keys.Home) { SetFromKeyboard(_minimum); e.Handled = true; }
            else if (e.KeyCode == Keys.End) { SetFromKeyboard(_maximum); e.Handled = true; }
        }
        base.OnKeyDown(e);
    }

    private void SetFromKeyboard(int value)
    {
        var before = _value;
        Value = value;
        if (_value != before) ValueCommitted?.Invoke(this, EventArgs.Empty);
    }

    private void SetFromX(int x)
    {
        var before = _value;
        const float padding = 11f;
        var usable = Math.Max(1f, Width - padding * 2);
        var t = Math.Clamp((x - padding) / usable, 0f, 1f);
        Value = (int)Math.Round(_minimum + t * (_maximum - _minimum), MidpointRounding.AwayFromZero);
        if (_value != before) _dragChanged = true;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        const float padding = 11f;
        var y = Height / 2f;
        var x0 = padding;
        var x1 = Width - padding;
        var track = new RectangleF(x0, y - 3, Math.Max(1, x1 - x0), 6);
        Theme.FillRounded(g, track, 3, Enabled ? Theme.Border : Theme.BorderSoft);
        var ratio = (_value - _minimum) / (double)(_maximum - _minimum);
        var knobX = x0 + (float)(ratio * (x1 - x0));
        if (Enabled)
        {
            Theme.FillRounded(g, new RectangleF(x0, y - 3, Math.Max(0, knobX - x0), 6), 3, AccentColor);
            using var glow = new SolidBrush(Theme.Alpha(AccentColor, _hover || _dragging || Focused ? 55 : 25));
            g.FillEllipse(glow, knobX - 13, y - 13, 26, 26);
        }
        using var thumb = new SolidBrush(Enabled ? (_hover || _dragging || Focused ? Color.White : Theme.Text) : Theme.Faint);
        g.FillEllipse(thumb, knobX - 9, y - 9, 18, 18);
        using var inner = new SolidBrush(Enabled ? AccentColor : Theme.Muted);
        g.FillEllipse(inner, knobX - 3, y - 3, 6, 6);
    }
}

public sealed class PillLabel : Control
{
    private string _text = string.Empty;
    public Color PillColor { get; set; } = Theme.Alpha(Theme.Green, 26);
    public Color PillBorder { get; set; } = Theme.Alpha(Theme.Green, 95);
    public Color TextColor { get; set; } = Theme.Green;
    public bool Dot { get; set; } = true;

    [AllowNull]
    public override string Text
    {
        get => _text;
        set { _text = value ?? string.Empty; Invalidate(); }
    }

    public PillLabel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Font = Theme.Font(8.5f, FontStyle.Bold);
        Height = 28;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        var rect = new RectangleF(0, 0, Width, Height);
        Theme.FillRounded(g, rect, Height / 2f, PillColor);
        Theme.DrawRounded(g, new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), Height / 2f, PillBorder);
        var x = 12f;
        if (Dot)
        {
            using var dot = new SolidBrush(TextColor);
            g.FillEllipse(dot, x, Height / 2f - 3f, 6, 6);
            x += 12f;
        }
        using var brush = new SolidBrush(TextColor);
        using var sf = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
        g.DrawString(_text, Font, brush, new RectangleF(x, 0, Width - x - 8, Height), sf);
    }
}

public sealed class ToastControl : Control
{
    public string Message { get; set; } = string.Empty;
    public LogLevel Level { get; set; } = LogLevel.Info;

    public ToastControl()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Theme.Bg;
        Font = Theme.Font(9.25f);
        Visible = false;
        Size = new Size(470, 64);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        var accent = Level switch
        {
            LogLevel.Success => Theme.Green,
            LogLevel.Warning => Theme.Amber,
            LogLevel.Error => Theme.Red,
            _ => Theme.Accent
        };
        var rect = new RectangleF(0, 0, Width, Height);
        var radius = Math.Min(12f, Height / 2f);
        Theme.FillRounded(g, rect, radius, Theme.CardAlt);
        Theme.DrawRounded(g, new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), radius, Theme.Alpha(accent, 120));
        using var bar = new SolidBrush(accent);
        Theme.FillRounded(g, new RectangleF(0, 6, 4, Math.Max(8, Height - 12)), 2, accent);
        using var dot = new SolidBrush(accent);
        g.FillEllipse(dot, 18, Height / 2f - 4f, 8, 8);
        using var brush = new SolidBrush(Theme.Text);
        using var sf = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter };
        g.DrawString(Message, Font, brush, new RectangleF(36, 2, Width - 52, Height - 4), sf);
    }
}
