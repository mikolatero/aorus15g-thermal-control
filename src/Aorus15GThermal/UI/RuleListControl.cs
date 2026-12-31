using System.Drawing.Drawing2D;
using System.Drawing.Text;
using Aorus15GThermal.Core;

namespace Aorus15GThermal.UI;

/// <summary>Lista dibujada de reglas de juego con botón Quitar por fila.</summary>
public sealed class RuleListControl : Control
{
    private readonly List<GameProfileRule> _rules = new();
    private int _scroll;
    private int _hoverRemove = -1;
    private const int RowHeight = 38;

    public event Action<string>? RemoveRequested;

    public RuleListControl()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.Selectable, true);
        BackColor = Theme.Card;
        TabStop = true;
        Height = 180;
    }

    public void SetRules(IEnumerable<GameProfileRule> rules)
    {
        _rules.Clear();
        _rules.AddRange(rules.Select(r => r.Clone()));
        ClampScroll();
        Invalidate();
    }

    private int VisibleRows => Math.Max(1, Height / RowHeight);

    private void ClampScroll()
    {
        _scroll = Math.Clamp(_scroll, 0, Math.Max(0, _rules.Count - VisibleRows));
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        ClampScroll();
        Invalidate();
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        var delta = e.Delta > 0 ? -1 : 1;
        var next = Math.Clamp(_scroll + delta, 0, Math.Max(0, _rules.Count - VisibleRows));
        if (next != _scroll)
        {
            _scroll = next;
            _hoverRemove = -1;
            Invalidate();
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var hover = IndexAt(e.Location);
        if (hover != _hoverRemove)
        {
            _hoverRemove = hover;
            Invalidate();
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hoverRemove != -1)
        {
            _hoverRemove = -1;
            Invalidate();
        }
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button != MouseButtons.Left) return;
        var index = IndexAt(e.Location);
        if (index >= 0 && index < _rules.Count)
            RemoveRequested?.Invoke(_rules[index].Executable);
    }

    private int IndexAt(Point location)
    {
        var row = location.Y / RowHeight;
        if (row < 0 || row >= VisibleRows) return -1;
        var index = _scroll + row;
        if (index < 0 || index >= _rules.Count) return -1;
        if (_rules.Count > VisibleRows)
        {
            // La primera fila se reserva para la indicación de desplazamiento.
        }
        var removeRect = new RectangleF(Width - 74, row * RowHeight + 8, 60, 22);
        return removeRect.Contains(location) ? index : -1;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        using (var bg = new SolidBrush(BackColor)) g.FillRectangle(bg, ClientRectangle);

        if (_rules.Count == 0)
        {
            using var emptyFont = Theme.Font(9f);
            using var emptyBrush = new SolidBrush(Theme.Faint);
            using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString("Aún no hay reglas. Añade el .exe de un juego para cambiar de perfil al abrirlo.", emptyFont, emptyBrush,
                new RectangleF(8, 0, Math.Max(20, Width - 16), Height), sf);
            return;
        }

        using var nameFont = Theme.Font(9f, FontStyle.Bold);
        using var nameBrush = new SolidBrush(Theme.Text);
        using var modeFont = Theme.Font(8.5f, FontStyle.Bold);
        using var modeBrush = new SolidBrush(Theme.Accent);
        using var removeFont = Theme.Font(8f, FontStyle.Bold);
        using var nameFmt = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
        using var modeFmt = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
        using var removeFmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };

        var visible = VisibleRows;
        for (var row = 0; row < visible; row++)
        {
            var index = _scroll + row;
            if (index >= _rules.Count) break;
            var rule = _rules[index];
            var y = row * RowHeight;
            var rowRect = new RectangleF(0, y + 2, Width - 2, RowHeight - 4);
            Theme.FillRounded(g, rowRect, 9, Theme.CardAlt);
            var removeRect = new RectangleF(Width - 74, y + 8, 60, 22);
            Theme.DrawRounded(g, rowRect, 9, Theme.BorderSoft);
            g.DrawString(rule.Executable, nameFont, nameBrush,
                new RectangleF(12, y, Math.Max(40, Width - 74 - 16 - 112), RowHeight), nameFmt);
            g.DrawString(FanModes.Label(rule.Mode), modeFont, modeBrush,
                new RectangleF(Width - 74 - 120, y, 108, RowHeight), modeFmt);

            var hovered = _hoverRemove == index;
            Theme.FillRounded(g, removeRect, 7, Theme.Alpha(Theme.Red, hovered ? 48 : 18));
            Theme.DrawRounded(g, removeRect, 7, Theme.Alpha(Theme.Red, hovered ? 150 : 75));
            using var removeBrush = new SolidBrush(Theme.Red);
            g.DrawString("Quitar", removeFont, removeBrush, removeRect, removeFmt);
        }

        if (_rules.Count > visible)
        {
            using var scrollFont = Theme.Font(7.5f);
            using var scrollBrush = new SolidBrush(Theme.Faint);
            using var sf = new StringFormat { Alignment = StringAlignment.Far };
            g.DrawString("Rueda del ratón para ver más", scrollFont, scrollBrush,
                new RectangleF(0, Height - 16, Width - 4, 16), sf);
        }
    }
}
