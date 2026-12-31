using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace Aorus15GThermal.UI;

public sealed class ThemedComboBox : ComboBox
{
    public ThemedComboBox()
    {
        DropDownStyle = ComboBoxStyle.DropDownList;
        FlatStyle = FlatStyle.Flat;
        BackColor = Theme.CardAlt;
        ForeColor = Theme.Text;
        Font = Theme.Font(9.25f);
        DrawMode = DrawMode.OwnerDrawFixed;
        ItemHeight = 26;
        IntegralHeight = false;
        DropDownHeight = 260;
    }

    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        e.DrawBackground();
        if (e.Index < 0 || e.Index >= Items.Count) return;
        var selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
        var background = selected ? Theme.Alpha(Theme.Accent, 55) : Theme.CardAlt;
        using (var brush = new SolidBrush(background))
            e.Graphics.FillRectangle(brush, e.Bounds);
        using var textBrush = new SolidBrush(selected ? Theme.Text : Theme.Text);
        using var sf = new StringFormat
        {
            LineAlignment = StringAlignment.Center,
            Trimming = StringTrimming.EllipsisCharacter,
            FormatFlags = StringFormatFlags.NoWrap
        };
        e.Graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        e.Graphics.DrawString(Items[e.Index]?.ToString(), Font, textBrush,
            new RectangleF(e.Bounds.X + 8, e.Bounds.Y, Math.Max(10, e.Bounds.Width - 12), e.Bounds.Height), sf);
        e.DrawFocusRectangle();
    }
}

public sealed class ThemedProgressBar : Control
{
    private double _value;
    public Color AccentColor { get; set; } = Theme.Accent;

    public double Value
    {
        get => _value;
        set
        {
            var clamped = Math.Clamp(value, 0, 1);
            if (Math.Abs(clamped - _value) < 0.0001) return;
            _value = clamped;
            Invalidate();
        }
    }

    public ThemedProgressBar()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Card;
        Height = 12;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var bg = new SolidBrush(BackColor))
            g.FillRectangle(bg, ClientRectangle);
        var track = new RectangleF(0, 0, Width, Height);
        Theme.FillRounded(g, track, Height / 2f, Theme.Border);
        if (_value > 0.001)
        {
            var fillWidth = Math.Max(Height, (float)(_value * Width));
            Theme.FillRounded(g, new RectangleF(0, 0, fillWidth, Height), Height / 2f, AccentColor);
        }
    }
}

/// <summary>Selector desplegable con aspecto oscuro propio (sustituye al ComboBox nativo).</summary>
public sealed class ThemedSelector : Control
{
    private readonly List<string> _items = new();
    private ContextMenuStrip? _menu;
    private int _selectedIndex = -1;
    private bool _hover;
    public event EventHandler? SelectedIndexChanged;
    public Color AccentColor { get; set; } = Theme.Accent;

    public int ItemCount => _items.Count;

    public int SelectedIndex
    {
        get => _selectedIndex;
        set
        {
            var clamped = _items.Count == 0 ? -1 : Math.Clamp(value, 0, _items.Count - 1);
            if (_selectedIndex == clamped) return;
            _selectedIndex = clamped;
            Invalidate();
            SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public ThemedSelector()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.Selectable, true);
        BackColor = Theme.Card;
        Font = Theme.Font(9.25f);
        Height = 32;
        TabStop = true;
        Cursor = Cursors.Hand;
    }

    public void AddItems(params string[] items)
    {
        _items.AddRange(items);
        if (_selectedIndex < -1 || _selectedIndex >= _items.Count) _selectedIndex = _items.Count > 0 ? 0 : -1;
        Invalidate();
    }

    public void ClearItems()
    {
        _items.Clear();
        _selectedIndex = -1;
        Invalidate();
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
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (!Enabled || e.Button != MouseButtons.Left) return;
        Focus();
        OpenMenu();
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (!Enabled || _items.Count == 0) return;
        SelectedIndex = Math.Clamp(_selectedIndex + (e.Delta > 0 ? -1 : 1), 0, _items.Count - 1);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (Enabled && _items.Count > 0)
        {
            if (e.KeyCode is Keys.Up or Keys.Left)
            {
                SelectedIndex = Math.Max(0, _selectedIndex - 1);
                e.Handled = true;
            }
            else if (e.KeyCode is Keys.Down or Keys.Right)
            {
                SelectedIndex = Math.Min(_items.Count - 1, _selectedIndex + 1);
                e.Handled = true;
            }
            else if (e.KeyCode is Keys.Enter or Keys.Space)
            {
                OpenMenu();
                e.Handled = true;
            }
        }
        base.OnKeyDown(e);
    }

    private void OpenMenu()
    {
        if (_items.Count == 0) return;
        _menu ??= new ContextMenuStrip { ShowImageMargin = false, ShowCheckMargin = true, Renderer = new DarkMenuRenderer() };
        _menu.Items.Clear();
        for (var i = 0; i < _items.Count; i++)
        {
            var index = i;
            var item = new ToolStripMenuItem(_items[i]) { Checked = i == _selectedIndex };
            item.Click += (_, _) => SelectedIndex = index;
            _menu.Items.Add(item);
        }
        _menu.Show(this, new Point(0, Height + 2));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        var rect = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
        Theme.FillRounded(g, rect, 8, Enabled ? (_hover || Focused ? Theme.CardHover : Theme.CardAlt) : Theme.BorderSoft);
        Theme.DrawRounded(g, rect, 8, Enabled && (Focused || _hover) ? Theme.Alpha(AccentColor, 150) : Theme.Border);
        var text = _selectedIndex >= 0 && _selectedIndex < _items.Count ? _items[_selectedIndex] : string.Empty;
        using var textBrush = new SolidBrush(Enabled ? Theme.Text : Theme.Faint);
        using var sf = new StringFormat
        {
            LineAlignment = StringAlignment.Center,
            Trimming = StringTrimming.EllipsisCharacter,
            FormatFlags = StringFormatFlags.NoWrap
        };
        g.DrawString(text, Font, textBrush, new RectangleF(11, 0, Math.Max(10, Width - 44), Height), sf);
        using var arrowPen = new Pen(Enabled ? Theme.Muted : Theme.Faint, 1.7f)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round
        };
        var cx = Width - 18f;
        var cy = Height / 2f;
        g.DrawLines(arrowPen, new[]
        {
            new PointF(cx - 4.5f, cy - 2f), new PointF(cx, cy + 2.5f), new PointF(cx + 4.5f, cy - 2f)
        });
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _menu?.Dispose();
        base.Dispose(disposing);
    }
}

public sealed class DarkColorTable : ProfessionalColorTable
{
    public override Color ToolStripDropDownBackground => Theme.CardAlt;
    public override Color MenuBorder => Theme.Border;
    public override Color MenuItemBorder => Color.Transparent;
    public override Color MenuItemSelected => Theme.Alpha(Theme.Accent, 60);
    public override Color MenuItemSelectedGradientBegin => Theme.Alpha(Theme.Accent, 60);
    public override Color MenuItemSelectedGradientEnd => Theme.Alpha(Theme.Accent, 60);
    public override Color ImageMarginGradientBegin => Theme.CardAlt;
    public override Color ImageMarginGradientMiddle => Theme.CardAlt;
    public override Color ImageMarginGradientEnd => Theme.CardAlt;
    public override Color SeparatorDark => Theme.Border;
    public override Color SeparatorLight => Theme.Border;
}

public sealed class DarkMenuRenderer : ToolStripProfessionalRenderer
{
    public DarkMenuRenderer() : base(new DarkColorTable())
    {
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = e.Item.Enabled ? Theme.Text : Theme.Faint;
        base.OnRenderItemText(e);
    }

    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
    {
        e.ArrowColor = e.Item?.Enabled == false ? Theme.Faint : Theme.Text;
        base.OnRenderArrow(e);
    }
}
