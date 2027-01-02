using System.Drawing.Drawing2D;
using System.Drawing.Text;
using Aorus15GThermal.Core;

namespace Aorus15GThermal.UI;

public sealed class GaugeCard : Control
{
    private string _title = "CPU";
    private string _subTitle = string.Empty;
    private double? _value;
    private Color _accentColor = Theme.Accent;

    public string Title
    {
        get => _title;
        set { if (_title == value) return; _title = value; Invalidate(); }
    }

    public string SubTitle
    {
        get => _subTitle;
        set { if (_subTitle == value) return; _subTitle = value; Invalidate(); }
    }

    public double? Value
    {
        get => _value;
        set
        {
            if (Nullable.Equals(_value, value)) return;
            _value = value;
            Invalidate();
        }
    }

    public Color AccentColor
    {
        get => _accentColor;
        set { if (_accentColor == value) return; _accentColor = value; Invalidate(); }
    }

    public GaugeCard()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Card;
        MinimumSize = new Size(180, 200);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        var bounds = new RectangleF(0, 0, Width, Height);
        Theme.DrawCard(g, bounds);

        using var dot = new SolidBrush(AccentColor);
        g.FillEllipse(dot, 20, 22, 7, 7);
        using var titleFont = Theme.Font(10.5f, FontStyle.Bold);
        using var titleBrush = new SolidBrush(Theme.Text);
        g.DrawString(Title, titleFont, titleBrush, 34, 15);
        using var subFont = Theme.Font(8.5f);
        using var subBrush = new SolidBrush(Theme.Muted);
        using var subFormat = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
        g.DrawString(string.IsNullOrWhiteSpace(SubTitle) ? "Temperatura actual" : SubTitle, subFont, subBrush,
            new RectangleF(20, 39, Math.Max(20, Width - 40), 20), subFormat);

        var diameter = Math.Max(80f, Math.Min(Width - 58f, Height - 86f));
        var center = new PointF(Width / 2f, 60f + diameter / 2f);
        var arcRect = new RectangleF(center.X - diameter / 2f, center.Y - diameter / 2f, diameter, diameter);
        const float startAngle = 140f;
        const float sweep = 260f;
        var ratio = Value is double v ? Math.Clamp((v - 20.0) / 90.0, 0, 1) : 0;

        using (var trackPen = new Pen(Theme.Border, 11f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawArc(trackPen, arcRect, startAngle, sweep);

        if (ratio > 0)
        {
            using var glowPen = new Pen(Theme.Alpha(AccentColor, 32), 21f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawArc(glowPen, arcRect, startAngle, sweep * (float)ratio);
            using var valuePen = new Pen(AccentColor, 11f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawArc(valuePen, arcRect, startAngle, sweep * (float)ratio);
        }

        var valueText = Value is double shown ? shown.ToString("0.0") + "°" : "—";
        using var valueFont = Theme.Font(Value is null ? 30f : 31f, FontStyle.Bold);
        using var valueBrush = new SolidBrush(Value is null ? Theme.Faint : Theme.Text);
        using var centerFormat = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(valueText, valueFont, valueBrush, new RectangleF(center.X - 100, center.Y - 38, 200, 62), centerFormat);
        using var unitFont = Theme.Font(9.5f, FontStyle.Bold);
        using var unitBrush = new SolidBrush(Value is null ? Theme.Faint : AccentColor);
        g.DrawString(Value is null ? "SIN DATO" : "C", unitFont, unitBrush, new RectangleF(center.X - 60, center.Y + 20, 120, 22), centerFormat);
    }
}

public sealed class SparkChart : Control
{
    private List<HistoryPoint> _data = new();
    private const double WindowSeconds = 360.0;

    public SparkChart()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Card;
    }

    public void SetHistory(IReadOnlyList<HistoryPoint> history)
    {
        _data = history.Count > 400 ? history.Skip(history.Count - 400).ToList() : history.ToList();
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.Clear(BackColor);

        var plot = new RectangleF(48, 12, Math.Max(20, Width - 66), Math.Max(20, Height - 44));
        using (var plotPath = Theme.RoundedPath(plot, 10))
        using (var plotBrush = new SolidBrush(Theme.Plot))
            g.FillPath(plotBrush, plotPath);

        using var gridPen = new Pen(Theme.BorderSoft, 1f) { DashStyle = DashStyle.Dash };
        using var axisFont = Theme.Font(8f);
        using var axisBrush = new SolidBrush(Theme.Muted);
        using var rightFormat = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center };
        using var centerFormat = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        const double minY = 30, maxY = 105;
        for (var temp = 30; temp <= 90; temp += 15)
        {
            var y = plot.Bottom - (float)((temp - minY) / (maxY - minY) * plot.Height);
            g.DrawLine(gridPen, plot.Left + 1, y, plot.Right - 1, y);
            g.DrawString($"{temp}°", axisFont, axisBrush, new RectangleF(4, y - 8, 38, 16), rightFormat);
        }
        g.DrawString("105°", axisFont, axisBrush, new RectangleF(4, plot.Top - 2, 38, 16), rightFormat);

        for (var i = 0; i <= 3; i++)
        {
            var x = plot.Left + plot.Width * i / 3f;
            if (i > 0 && i < 3) g.DrawLine(gridPen, x, plot.Top + 1, x, plot.Bottom - 1);
            var label = i == 3 ? "Ahora" : $"-{(3 - i) * 2} min";
            var rect = new RectangleF(x - 32, plot.Bottom + 5, 64, 18);
            g.DrawString(label, axisFont, axisBrush, rect, centerFormat);
        }

        if (_data.Count == 0)
        {
            using var emptyFont = Theme.Font(9.5f);
            using var emptyBrush = new SolidBrush(Theme.Faint);
            g.DrawString("Esperando las primeras lecturas…", emptyFont, emptyBrush, plot, centerFormat);
            return;
        }

        var latest = _data[^1].Timestamp;
        var cutoff = latest.AddSeconds(-WindowSeconds);
        var cpuPoints = new List<PointF>();
        var gpuPoints = new List<PointF>();
        foreach (var point in _data)
        {
            if (point.Timestamp < cutoff || point.Timestamp > latest) continue;
            var x = plot.Right - (float)((latest - point.Timestamp).TotalSeconds / WindowSeconds) * plot.Width;
            if (point.CpuTemp is double cpu)
                cpuPoints.Add(new PointF(x, MapY(plot, cpu, minY, maxY)));
            if (point.GpuTemp is double gpu)
                gpuPoints.Add(new PointF(x, MapY(plot, gpu, minY, maxY)));
        }

        var state = g.Save();
        g.SetClip(plot);
        DrawSeries(g, plot, cpuPoints, Theme.Accent, fill: true);
        DrawSeries(g, plot, gpuPoints, Theme.Amber, fill: false);
        g.Restore(state);
    }

    private static float MapY(RectangleF plot, double value, double min, double max) =>
        plot.Bottom - (float)((Math.Clamp(value, min, max) - min) / (max - min) * plot.Height);

    private static void DrawSeries(Graphics g, RectangleF plot, List<PointF> points, Color color, bool fill)
    {
        if (points.Count == 0) return;
        if (fill && points.Count >= 2)
        {
            using var area = new GraphicsPath();
            area.AddLine(points[0].X, plot.Bottom, points[0].X, points[0].Y);
            for (var i = 1; i < points.Count; i++) area.AddLine(points[i - 1], points[i]);
            area.AddLine(points[^1].X, points[^1].Y, points[^1].X, plot.Bottom);
            area.CloseFigure();
            using var gradient = new LinearGradientBrush(
                new RectangleF(plot.X, plot.Y, plot.Width, Math.Max(1, plot.Height)),
                Theme.Alpha(color, 58), Theme.Alpha(color, 2), LinearGradientMode.Vertical);
            g.FillPath(gradient, area);
        }

        if (points.Count >= 2)
        {
            using var pen = new Pen(color, 2.4f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawLines(pen, points.ToArray());
        }
        else
        {
            using var brush = new SolidBrush(color);
            g.FillEllipse(brush, points[0].X - 3, points[0].Y - 3, 6, 6);
        }

        var last = points[^1];
        using var halo = new SolidBrush(Theme.Alpha(color, 55));
        g.FillEllipse(halo, last.X - 7, last.Y - 7, 14, 14);
        using var dot = new SolidBrush(color);
        g.FillEllipse(dot, last.X - 3.5f, last.Y - 3.5f, 7, 7);
    }
}

public sealed class MetricCard : Control
{
    private string _title = string.Empty;
    private string _value = "—";
    private string _subtitle = string.Empty;
    private string _glyph = "•";
    private Color _accentColor = Theme.Accent;

    public string Title
    {
        get => _title;
        set { if (_title == value) return; _title = value; Invalidate(); }
    }

    public string Value
    {
        get => _value;
        set { if (_value == value) return; _value = value; Invalidate(); }
    }

    public string Subtitle
    {
        get => _subtitle;
        set { if (_subtitle == value) return; _subtitle = value; Invalidate(); }
    }

    public string Glyph
    {
        get => _glyph;
        set { if (_glyph == value) return; _glyph = value; Invalidate(); }
    }

    public Color AccentColor
    {
        get => _accentColor;
        set { if (_accentColor == value) return; _accentColor = value; Invalidate(); }
    }

    public MetricCard()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Card;
        Height = 96;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        var rect = new RectangleF(0, 0, Width, Height);
        Theme.DrawCard(g, rect);
        using var titleFont = Theme.Font(8f, FontStyle.Bold);
        using var titleBrush = new SolidBrush(Theme.Muted);
        g.DrawString(Title.ToUpperInvariant(), titleFont, titleBrush, 18, 13);
        using var valueFont = Theme.Font(Height < 90 ? 18f : 20f, FontStyle.Bold);
        using var valueBrush = new SolidBrush(Theme.Text);
        using var valueFormat = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
        g.DrawString(Value, valueFont, valueBrush, new RectangleF(18, 30, Math.Max(20, Width - 70), 38), valueFormat);
        using var subFont = Theme.Font(8.25f);
        using var subBrush = new SolidBrush(Theme.Muted);
        g.DrawString(Subtitle, subFont, subBrush, new RectangleF(18, Height - 25, Math.Max(20, Width - 36), 18), valueFormat);
        using var glyphFont = Theme.SymbolFont(18f);
        using var glyphBrush = new SolidBrush(Theme.Alpha(AccentColor, 185));
        using var right = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center };
        g.DrawString(Glyph, glyphFont, glyphBrush, new RectangleF(Width - 62, 16, 42, 42), right);
    }
}

public sealed class FanSummaryCard : Control
{
    private SensorFrame? _frame;
    private ThermalState _state = new();

    public FanSummaryCard()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Card;
    }

    public void SetData(SensorFrame? frame, ThermalState state)
    {
        _frame = frame;
        _state = state;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        Theme.DrawCard(g, new RectangleF(0, 0, Width, Height));
        using var titleFont = Theme.Font(10.5f, FontStyle.Bold);
        using var titleBrush = new SolidBrush(Theme.Text);
        g.DrawString("VENTILACIÓN", titleFont, titleBrush, 20, 15);

        var statusColor = _state.FirmwareStatus.StartsWith("SIMULACIÓN", StringComparison.OrdinalIgnoreCase)
            ? Theme.Amber
            : _state.FirmwareAvailable ? Theme.Green : Theme.Red;
        var statusText = _state.FirmwareStatus.StartsWith("SIMULACIÓN", StringComparison.OrdinalIgnoreCase)
            ? "SIMULACIÓN"
            : _state.FirmwareAvailable ? "WMI ACPI · OK" : "WMI NO DISPONIBLE";
        using var statusFont = Theme.Font(8f, FontStyle.Bold);
        using var statusBrush = new SolidBrush(statusColor);
        using var statusFmt = new StringFormat { Alignment = StringAlignment.Far };
        g.DrawString(statusText, statusFont, statusBrush, new RectangleF(Width / 2f, 18, Width / 2f - 20, 18), statusFmt);

        var columnWidth = (Width - 40) / 2f;
        DrawFan(g, 20, columnWidth, "VENTILADOR CPU", _frame?.Fan1Rpm);
        DrawFan(g, 20 + columnWidth, columnWidth, "VENTILADOR GPU", _frame?.Fan2Rpm);

        var separatorY = 135f;
        if (Height < 250) separatorY = Height * 0.5f;
        using (var sep = new Pen(Theme.BorderSoft, 1f))
            g.DrawLine(sep, 20, separatorY, Width - 20, separatorY);

        var simulation = _state.FirmwareStatus.StartsWith("SIMULACIÓN", StringComparison.OrdinalIgnoreCase);
        var controllable = _state.FirmwareAvailable || simulation;
        var profileLabel = !controllable ? "Sin control WMI" :
            _state.CurveCalibrationActive ? "Calibración en curso" :
            _state.HotkeyOverride ? (_state.TemporaryMaxUntil is DateTime until
                ? $"Máximo F1 · {FormatRemaining(until)}"
                : "Máximo F1 temporal") :
            _state.GuardActive ? "Guardián térmico" :
            _state.CurveFallback ? "Mi curva · respaldo" : FanModes.Label(_state.Mode);
        var profileColor = !controllable ? Theme.Red :
            _state.HotkeyOverride || _state.GuardActive || _state.CurveCalibrationActive ? Theme.Amber : Theme.Text;
        var output = !controllable ? "—" :
            _state.EffectivePercent is int pct ? $"{pct} %" :
            _state.Mode is FanMode.Normal or FanMode.Quiet or FanMode.Gaming ? "Automática" : "—";
        var outputColor = !controllable ? Theme.Faint :
            _state.HotkeyOverride || _state.GuardActive || _state.CurveCalibrationActive ? Theme.Amber : Theme.Text;

        using var labelFont = Theme.Font(8.25f);
        using var labelBrush = new SolidBrush(Theme.Muted);
        using var valueFont = Theme.Font(10.5f, FontStyle.Bold);
        g.DrawString("PERFIL ACTIVO", labelFont, labelBrush, 20, separatorY + 14);
        using (var valueBrush = new SolidBrush(profileColor))
            g.DrawString(profileLabel, valueFont, valueBrush, 20, separatorY + 33);

        var rightX = Width / 2f + 4;
        g.DrawString("SALIDA", labelFont, labelBrush, rightX, separatorY + 14);
        using (var valueBrush = new SolidBrush(outputColor))
            g.DrawString(output, valueFont, valueBrush, rightX, separatorY + 33);

        if (Height > 250)
        {
            using var sourceFont = Theme.Font(7.75f);
            using var sourceBrush = new SolidBrush(Theme.Faint);
            using var sourceFmt = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
            g.DrawString("Sensores: " + (_frame?.Source ?? "esperando…"), sourceFont, sourceBrush,
                new RectangleF(20, Height - 27, Width - 40, 18), sourceFmt);
        }
    }

    private void DrawFan(Graphics g, float x, float width, string label, double? rpm)
    {
        using var labelFont = Theme.Font(8f, FontStyle.Bold);
        using var labelBrush = new SolidBrush(Theme.Muted);
        g.DrawString(label, labelFont, labelBrush, x, 54);
        using var valueFont = Theme.Font(width < 155 ? 22f : 26f, FontStyle.Bold);
        var text = rpm is double value ? value.ToString("0") : "—";
        using var valueBrush = new SolidBrush(rpm is null ? Theme.Faint : Theme.Text);
        g.DrawString(text, valueFont, valueBrush, x, 70);
        var textWidth = g.MeasureString(text, valueFont).Width;
        using var unitFont = Theme.Font(8.5f, FontStyle.Bold);
        using var unitBrush = new SolidBrush(Theme.Accent);
        g.DrawString("RPM", unitFont, unitBrush, x + textWidth + 7, 91);
    }

    private static string FormatRemaining(DateTime until)
    {
        var remaining = until - DateTime.Now;
        if (remaining < TimeSpan.Zero) remaining = TimeSpan.Zero;
        return $"{(int)remaining.TotalMinutes:00}:{remaining.Seconds:00}";
    }
}

public sealed class ModeTile : Button
{
    private bool _hover;
    public FanMode Mode { get; set; } = FanMode.Normal;
    public bool Selected { get; set; }
    public string Glyph { get; set; } = "•";
    public Color AccentColor { get; set; } = Theme.Accent;

    public ModeTile()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
        BackColor = Theme.Card;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        UseMnemonic = false;
        Cursor = Cursors.Hand;
        TabStop = true;
        Height = 118;
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (Width > 2 && Height > 2) Theme.SetRegion(this, 16);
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

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        Cursor = Enabled ? Cursors.Hand : Cursors.Default;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        var rect = new RectangleF(0, 0, Width, Height);
        var fill = !Enabled ? Theme.Card :
            Selected ? Theme.Alpha(AccentColor, 24) : _hover ? Theme.CardHover : Theme.Card;
        Theme.FillRounded(g, rect, 16, fill);
        Theme.DrawRounded(g, new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), 16,
            Selected ? Theme.Alpha(AccentColor, 170) : _hover ? Theme.Alpha(AccentColor, 65) : Theme.Border,
            Selected ? 1.4f : 1f);

        using var iconBrush = new SolidBrush(Enabled ? Theme.Alpha(AccentColor, 28) : Theme.BorderSoft);
        g.FillEllipse(iconBrush, 17, 16, 36, 36);
        using var glyphFont = Theme.SymbolFont(14.5f, FontStyle.Bold);
        using var glyphBrush = new SolidBrush(Enabled ? AccentColor : Theme.Faint);
        using var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(Glyph, glyphFont, glyphBrush, new RectangleF(17, 16, 36, 36), center);

        using var titleFont = Theme.Font(11.5f, FontStyle.Bold);
        using var titleBrush = new SolidBrush(Enabled ? Theme.Text : Theme.Faint);
        g.DrawString(FanModes.Label(Mode), titleFont, titleBrush, 63, 18);

        using var descFont = Theme.Font(8.5f);
        using var descBrush = new SolidBrush(Enabled ? Theme.Muted : Theme.Faint);
        using var descFmt = new StringFormat { Trimming = StringTrimming.EllipsisWord };
        g.DrawString(FanModes.Description(Mode), descFont, descBrush, new RectangleF(19, 61, Math.Max(20, Width - 38), Math.Max(20, Height - 68)), descFmt);

        var ring = new RectangleF(Width - 29, 17, 14, 14);
        using var ringPen = new Pen(Selected ? AccentColor : Theme.Alpha(Theme.Muted, 100), 1.4f);
        g.DrawEllipse(ringPen, ring);
        if (Selected)
        {
            using var checkPen = new Pen(AccentColor, 1.8f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round
            };
            g.DrawLines(checkPen, new[]
            {
                new PointF(ring.X + 3.1f, ring.Y + 7.1f),
                new PointF(ring.X + 6.0f, ring.Y + 10.0f),
                new PointF(ring.X + 10.9f, ring.Y + 4.2f)
            });
        }
        if (Focused && Enabled)
            Theme.DrawRounded(g, new RectangleF(3, 3, Width - 6, Height - 6), 13, Theme.Alpha(Theme.Text, 80));
    }
}

public sealed class CurveEditor : Control
{
    private const float PadLeft = 50f;
    private const float PadRight = 18f;
    private const float PadTop = 22f;
    private const float PadBottom = 36f;
    private readonly List<CurvePoint> _points = FanMathDefault();
    private int _selected;
    private int _dragIndex = -1;
    private int _hoverIndex = -1;
    private bool _dragging;
    private bool _readOnly;

    public event EventHandler? PointsChanged;
    public Color AccentColor { get; set; } = Theme.Accent;
    public bool ReadOnly
    {
        get => _readOnly;
        set
        {
            _readOnly = value;
            Cursor = value ? Cursors.Default : Cursors.Cross;
            TabStop = !value;
            Invalidate();
        }
    }
    public IReadOnlyList<CurvePoint> Points => _points.Select(p => p.Clone()).ToList();
    public int SelectedIndex => _selected;
    public CurvePoint? SelectedPoint => _selected >= 0 && _selected < _points.Count ? _points[_selected] : null;

    public CurveEditor()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.Selectable, true);
        BackColor = Theme.Card;
        TabStop = true;
        Cursor = Cursors.Cross;
        MinimumSize = new Size(260, 240);
    }

    private static List<CurvePoint> FanMathDefault() => FanMath.DefaultCurve();

    private RectangleF PlotRect => new(
        PadLeft, PadTop,
        Math.Max(20, Width - PadLeft - PadRight),
        Math.Max(20, Height - PadTop - PadBottom));

    public void SetPoints(IEnumerable<CurvePoint> points, bool notify = false)
    {
        _points.Clear();
        _points.AddRange(FanMath.SanitizeCurve(points));
        _selected = Math.Clamp(_selected, 0, _points.Count - 1);
        Invalidate();
        if (notify) RaisePointsChanged();
    }

    public void SetPreset(string name)
    {
        _points.Clear();
        _points.AddRange(FanMath.PresetCurve(name));
        _selected = Math.Min(_selected, _points.Count - 1);
        Invalidate();
        RaisePointsChanged();
    }

    public void MoveSelected(int deltaTemp, int deltaPercent)
    {
        if (_selected < 0 || _selected >= _points.Count) return;
        var i = _selected;
        var point = _points[i];
        var minTemp = i > 0 ? _points[i - 1].Temperature + 1 : FanMath.MinCurveTemp;
        var maxTemp = i < _points.Count - 1 ? _points[i + 1].Temperature - 1 : FanMath.MaxCurveTemp;
        var minPct = i > 0 ? _points[i - 1].Percent : FanMath.MinPercent;
        var maxPct = i < _points.Count - 1 ? _points[i + 1].Percent : FanMath.MaxPercent;
        var newTemp = Math.Clamp(point.Temperature + deltaTemp, minTemp, maxTemp);
        var newPct = Math.Clamp(point.Percent + deltaPercent, minPct, maxPct);
        if (newTemp == point.Temperature && newPct == point.Percent) return;
        point.Temperature = newTemp;
        point.Percent = newPct;
        Invalidate();
        RaisePointsChanged();
    }

    public bool RemoveSelected()
    {
        if (_points.Count <= FanMath.MinCurvePoints || _selected < 0 || _selected >= _points.Count) return false;
        _points.RemoveAt(_selected);
        _selected = Math.Min(_selected, _points.Count - 1);
        Invalidate();
        RaisePointsChanged();
        return true;
    }

    protected override bool IsInputKey(Keys keyData)
    {
        var key = keyData & Keys.KeyCode;
        if (key is Keys.Left or Keys.Right or Keys.Up or Keys.Down or Keys.Delete) return true;
        return base.IsInputKey(keyData);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (ReadOnly) return;
        Focus();
        var hit = HitTest(e.Location);
        if (e.Button == MouseButtons.Right)
        {
            if (hit >= 0 && _points.Count > FanMath.MinCurvePoints)
            {
                _points.RemoveAt(hit);
                _selected = Math.Clamp(hit, 0, _points.Count - 1);
                Invalidate();
                RaisePointsChanged();
            }
            return;
        }
        if (e.Button != MouseButtons.Left) return;
        if (hit >= 0)
        {
            _selected = hit;
            _dragIndex = hit;
            _dragging = true;
            Capture = true;
            Invalidate();
            return;
        }
        if (_points.Count >= FanMath.MaxCurvePoints) return;
        var (rawTemp, _) = FromPixel(e.Location);
        var temperature = Math.Clamp((int)Math.Round(rawTemp), FanMath.MinCurveTemp, FanMath.MaxCurveTemp);
        if (_points.Any(p => Math.Abs(p.Temperature - temperature) < 2)) return;
        var percent = InsertionPercent(temperature);
        var index = _points.FindIndex(p => p.Temperature > temperature);
        if (index < 0) index = _points.Count;
        _points.Insert(index, new CurvePoint(temperature, percent));
        _selected = index;
        _dragIndex = index;
        _dragging = true;
        Capture = true;
        Invalidate();
        RaisePointsChanged();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (ReadOnly) return;
        if (_dragging && _dragIndex >= 0 && _dragIndex < _points.Count)
        {
            var (rawTemp, rawPercent) = FromPixel(e.Location);
            var i = _dragIndex;
            var minTemp = i > 0 ? _points[i - 1].Temperature + 1 : FanMath.MinCurveTemp;
            var maxTemp = i < _points.Count - 1 ? _points[i + 1].Temperature - 1 : FanMath.MaxCurveTemp;
            var temp = minTemp <= maxTemp
                ? Math.Clamp((int)Math.Round(rawTemp), minTemp, maxTemp)
                : _points[i].Temperature;
            var minPct = i > 0 ? _points[i - 1].Percent : FanMath.MinPercent;
            var maxPct = i < _points.Count - 1 ? _points[i + 1].Percent : FanMath.MaxPercent;
            var pct = Math.Clamp(QuantizePercent(rawPercent), minPct, maxPct);
            _points[i].Temperature = temp;
            _points[i].Percent = pct;
            Invalidate();
            return;
        }
        var hover = HitTest(e.Location);
        if (hover != _hoverIndex)
        {
            _hoverIndex = hover;
            Invalidate();
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (ReadOnly) return;
        Capture = false;
        if (_dragging)
        {
            _dragging = false;
            _dragIndex = -1;
            Invalidate();
            RaisePointsChanged();
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (!_dragging)
        {
            _hoverIndex = -1;
            Invalidate();
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (ReadOnly)
        {
            base.OnKeyDown(e);
            return;
        }
        switch (e.KeyCode)
        {
            case Keys.Left: MoveSelected(-1, 0); e.Handled = true; break;
            case Keys.Right: MoveSelected(1, 0); e.Handled = true; break;
            case Keys.Up: MoveSelected(0, 5); e.Handled = true; break;
            case Keys.Down: MoveSelected(0, -5); e.Handled = true; break;
            case Keys.Delete: RemoveSelected(); e.Handled = true; break;
        }
        base.OnKeyDown(e);
    }

    private void RaisePointsChanged() => PointsChanged?.Invoke(this, EventArgs.Empty);

    private int InsertionPercent(int temperature)
    {
        var interpolated = QuantizePercent(FanMath.Interpolate(_points, temperature));
        var previous = _points.LastOrDefault(p => p.Temperature < temperature);
        var next = _points.FirstOrDefault(p => p.Temperature > temperature);
        var min = previous?.Percent ?? FanMath.MinPercent;
        var max = next?.Percent ?? FanMath.MaxPercent;
        return Math.Clamp(interpolated, min, Math.Max(min, max));
    }

    private int HitTest(Point location)
    {
        var best = -1;
        var bestDistance = 15f;
        var plot = PlotRect;
        for (var i = 0; i < _points.Count; i++)
        {
            var p = ToPixel(plot, _points[i]);
            var distance = (float)Math.Sqrt(Math.Pow(p.X - location.X, 2) + Math.Pow(p.Y - location.Y, 2));
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = i;
            }
        }
        return best;
    }

    private (double Temp, double Percent) FromPixel(Point location)
    {
        var plot = PlotRect;
        var tx = Math.Clamp((location.X - plot.Left) / plot.Width, 0f, 1f);
        var py = Math.Clamp((plot.Bottom - location.Y) / plot.Height, 0f, 1f);
        return (FanMath.MinCurveTemp + tx * (FanMath.MaxCurveTemp - FanMath.MinCurveTemp),
            FanMath.MinPercent + py * (FanMath.MaxPercent - FanMath.MinPercent));
    }

    private static PointF ToPixel(RectangleF plot, CurvePoint point)
    {
        var x = plot.Left + (point.Temperature - FanMath.MinCurveTemp) /
            (float)(FanMath.MaxCurveTemp - FanMath.MinCurveTemp) * plot.Width;
        var y = plot.Bottom - (point.Percent - FanMath.MinPercent) /
            (float)(FanMath.MaxPercent - FanMath.MinPercent) * plot.Height;
        return new PointF(x, y);
    }

    private static int QuantizePercent(double percent)
    {
        var steps = Math.Round(percent / FanMath.PercentStep, MidpointRounding.AwayFromZero) * FanMath.PercentStep;
        return Math.Clamp((int)steps, FanMath.MinPercent, FanMath.MaxPercent);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.Clear(BackColor);
        var plot = PlotRect;
        using (var plotPath = Theme.RoundedPath(plot, 10))
        using (var plotBrush = new SolidBrush(Theme.Plot))
        using (var plotPen = new Pen(Theme.BorderSoft, 1f))
        {
            g.FillPath(plotBrush, plotPath);
            g.DrawPath(plotPen, plotPath);
        }

        using var gridPen = new Pen(Theme.BorderSoft, 1f) { DashStyle = DashStyle.Dash };
        using var axisFont = Theme.Font(8f);
        using var axisBrush = new SolidBrush(Theme.Muted);
        using var rightFmt = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center };
        using var centerFmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };

        for (var pct = 30; pct <= 100; pct += 10)
        {
            var y = plot.Bottom - (pct - FanMath.MinPercent) / (float)(FanMath.MaxPercent - FanMath.MinPercent) * plot.Height;
            if (pct < 100) g.DrawLine(gridPen, plot.Left + 1, y, plot.Right - 1, y);
            g.DrawString($"{pct}%", axisFont, axisBrush, new RectangleF(4, y - 8, 40, 16), rightFmt);
        }
        for (var temp = 30; temp <= 100; temp += 10)
        {
            var x = plot.Left + (temp - FanMath.MinCurveTemp) / (float)(FanMath.MaxCurveTemp - FanMath.MinCurveTemp) * plot.Width;
            if (temp > 30) g.DrawLine(gridPen, x, plot.Top + 1, x, plot.Bottom - 1);
            g.DrawString($"{temp}°", axisFont, axisBrush, new RectangleF(x - 20, plot.Bottom + 5, 40, 18), centerFmt);
        }
        using var axisTitleFont = Theme.Font(7.75f, FontStyle.Bold);
        g.DrawString("VELOCIDAD", axisTitleFont, axisBrush, 18, 3);
        using var tempTitleFmt = new StringFormat { Alignment = StringAlignment.Far };
        g.DrawString("TEMPERATURA (°C)", axisTitleFont, axisBrush, new RectangleF(Width - 190, 3, 172, 16), tempTitleFmt);

        if (_points.Count == 0) return;

        var pixelPoints = _points.Select(p => ToPixel(plot, p)).ToList();
        var clipState = g.Save();
        g.SetClip(plot);
        using (var area = new GraphicsPath())
        {
            area.AddLine(plot.Left, plot.Bottom, pixelPoints[0].X, pixelPoints[0].Y);
            for (var i = 1; i < pixelPoints.Count; i++) area.AddLine(pixelPoints[i - 1], pixelPoints[i]);
            area.AddLine(pixelPoints[^1].X, pixelPoints[^1].Y, plot.Right, plot.Bottom);
            area.CloseFigure();
            using var gradient = new LinearGradientBrush(
                new RectangleF(plot.X, plot.Y, plot.Width, Math.Max(1, plot.Height)),
                Theme.Alpha(AccentColor, 68), Theme.Alpha(AccentColor, 3), LinearGradientMode.Vertical);
            g.FillPath(gradient, area);
        }
        using (var linePen = new Pen(AccentColor, 2.6f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawLines(linePen, pixelPoints.ToArray());
        g.Restore(clipState);

        if (_selected >= 0 && _selected < _points.Count)
        {
            var selectedPoint = _points[_selected];
            var selectedPixel = ToPixel(plot, selectedPoint);
            using var guidePen = new Pen(Theme.Alpha(AccentColor, 105), 1f) { DashStyle = DashStyle.Dot };
            g.DrawLine(guidePen, plot.Left, selectedPixel.Y, selectedPixel.X, selectedPixel.Y);
            g.DrawLine(guidePen, selectedPixel.X, selectedPixel.Y, selectedPixel.X, plot.Bottom);

            var label = $"{selectedPoint.Temperature} °C  ·  {selectedPoint.Percent} %";
            using var labelFont = Theme.Font(8.5f, FontStyle.Bold);
            var labelSize = g.MeasureString(label, labelFont);
            var pill = new RectangleF(selectedPixel.X - labelSize.Width / 2f - 10, selectedPixel.Y - 40, labelSize.Width + 20, 26);
            if (pill.Left < plot.Left + 4) pill.X = plot.Left + 4;
            if (pill.Right > plot.Right - 4) pill.X = plot.Right - pill.Width - 4;
            if (pill.Top < plot.Top + 4) pill.Y = selectedPixel.Y + 16;
            Theme.FillRounded(g, pill, 13, Color.FromArgb(235, 9, 15, 23));
            Theme.DrawRounded(g, pill, 13, Theme.Alpha(AccentColor, 150));
            using var labelBrush = new SolidBrush(Theme.Text);
            g.DrawString(label, labelFont, labelBrush, pill, centerFmt);
        }

        for (var i = 0; i < _points.Count; i++)
        {
            var pixel = pixelPoints[i];
            var selected = i == _selected;
            var hover = i == _hoverIndex;
            if (selected || hover)
            {
                using var halo = new SolidBrush(Theme.Alpha(AccentColor, selected ? 42 : 25));
                var radius = selected ? 13f : 11f;
                g.FillEllipse(halo, pixel.X - radius, pixel.Y - radius, radius * 2, radius * 2);
            }
            using var outer = new SolidBrush(Theme.Plot);
            g.FillEllipse(outer, pixel.X - (selected ? 8f : 6.5f), pixel.Y - (selected ? 8f : 6.5f), selected ? 16f : 13f, selected ? 16f : 13f);
            using var inner = new SolidBrush(AccentColor);
            g.FillEllipse(inner, pixel.X - (selected ? 5.5f : 4.5f), pixel.Y - (selected ? 5.5f : 4.5f), selected ? 11f : 9f, selected ? 11f : 9f);
        }
    }
}
