using System.Drawing.Drawing2D;

namespace Aorus15GThermal.UI;

public static class Theme
{
    public static readonly Color Bg = Color.FromArgb(9, 13, 18);
    public static readonly Color Sidebar = Color.FromArgb(12, 17, 24);
    public static readonly Color Card = Color.FromArgb(16, 23, 32);
    public static readonly Color CardAlt = Color.FromArgb(20, 29, 40);
    public static readonly Color CardHover = Color.FromArgb(24, 36, 49);
    public static readonly Color Plot = Color.FromArgb(11, 17, 25);
    public static readonly Color Border = Color.FromArgb(33, 47, 63);
    public static readonly Color BorderSoft = Color.FromArgb(26, 38, 51);
    public static readonly Color Text = Color.FromArgb(239, 244, 248);
    public static readonly Color Muted = Color.FromArgb(136, 154, 174);
    public static readonly Color Faint = Color.FromArgb(83, 101, 121);
    public static readonly Color Accent = Color.FromArgb(52, 214, 230);
    public static readonly Color AccentDeep = Color.FromArgb(20, 126, 143);
    public static readonly Color Amber = Color.FromArgb(255, 181, 84);
    public static readonly Color AmberDeep = Color.FromArgb(150, 93, 31);
    public static readonly Color Red = Color.FromArgb(255, 96, 110);
    public static readonly Color Green = Color.FromArgb(67, 214, 160);
    public static readonly Color Purple = Color.FromArgb(157, 130, 255);
    public static readonly Color Blue = Color.FromArgb(86, 156, 255);

    public static Font Font(float size, FontStyle style = FontStyle.Regular) =>
        new("Segoe UI", size, style, GraphicsUnit.Point);

    public static Font SymbolFont(float size, FontStyle style = FontStyle.Regular) =>
        new("Segoe UI Symbol", size, style, GraphicsUnit.Point);

    public static Font MonoFont(float size, FontStyle style = FontStyle.Regular) =>
        new("Cascadia Mono", size, style, GraphicsUnit.Point);

    public static Color Alpha(Color color, int alpha) =>
        Color.FromArgb(Math.Clamp(alpha, 0, 255), color.R, color.G, color.B);

    public static Color Mix(Color a, Color b, double amount)
    {
        amount = Math.Clamp(amount, 0, 1);
        return Color.FromArgb(
            (int)(a.A + (b.A - a.A) * amount),
            (int)(a.R + (b.R - a.R) * amount),
            (int)(a.G + (b.G - a.G) * amount),
            (int)(a.B + (b.B - a.B) * amount));
    }

    public static GraphicsPath RoundedPath(RectangleF rect, float radius)
    {
        var path = new GraphicsPath();
        if (rect.Width <= 0 || rect.Height <= 0)
        {
            path.AddRectangle(rect);
            return path;
        }
        var diameter = Math.Min(radius * 2, Math.Min(rect.Width, rect.Height));
        if (diameter <= 0.5f)
        {
            path.AddRectangle(rect);
            return path;
        }
        var arc = new RectangleF(rect.X, rect.Y, diameter, diameter);
        path.AddArc(arc, 180, 90);
        arc.X = rect.Right - diameter;
        path.AddArc(arc, 270, 90);
        arc.Y = rect.Bottom - diameter;
        path.AddArc(arc, 0, 90);
        arc.X = rect.X;
        path.AddArc(arc, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static void FillRounded(Graphics g, RectangleF rect, float radius, Color fill)
    {
        using var path = RoundedPath(rect, radius);
        using var brush = new SolidBrush(fill);
        g.FillPath(brush, path);
    }

    public static void DrawRounded(Graphics g, RectangleF rect, float radius, Color border, float width = 1f)
    {
        using var path = RoundedPath(rect, radius);
        using var pen = new Pen(border, width) { Alignment = PenAlignment.Inset };
        g.DrawPath(pen, path);
    }

    public static void DrawCard(Graphics g, RectangleF rect, Color? fill = null, Color? border = null, float radius = 18f)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Theme.FillRounded(g, rect, radius, fill ?? Card);
        Theme.DrawRounded(g, new RectangleF(rect.X + 0.5f, rect.Y + 0.5f, rect.Width - 1f, rect.Height - 1f),
            radius, border ?? Border, 1f);
    }

    public static void SetRegion(Control control, int radius)
    {
        var old = control.Region;
        control.Region = new Region(RoundedPath(new RectangleF(0, 0, control.Width, control.Height), radius));
        old?.Dispose();
    }

    public static string FormatTemp(double? value) => value is double v ? v.ToString("0.0") : "—";
    public static string FormatInt(double? value) => value is double v ? v.ToString("0") : "—";
}
