using Aorus15GThermal.Core;
using Aorus15GThermal.UI;

namespace Aorus15GThermal.Views;

public sealed class DashboardView : UserControl
{
    private readonly MainForm _host;
    private readonly GaugeCard _cpuGauge;
    private readonly GaugeCard _gpuGauge;
    private readonly FanSummaryCard _fanCard;
    private readonly CardPanel _chartCard;
    private readonly SparkChart _chart;
    private readonly Label _chartTitle;
    private readonly Label _chartHint;
    private readonly Label _cpuLegend;
    private readonly Label _gpuLegend;
    private readonly MetricCard _loadCard;
    private readonly MetricCard _freqCard;
    private readonly MetricCard _ramCard;
    private readonly MetricCard _guardCard;
    private SensorFrame? _frame;
    private ThermalState _state = new();

    public DashboardView(MainForm host)
    {
        _host = host;
        BackColor = Theme.Bg;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);

        _cpuGauge = new GaugeCard
        {
            Title = "CPU",
            SubTitle = string.IsNullOrWhiteSpace(host.WindowsFeed?.CpuName) ? "Temperatura del procesador" : host.WindowsFeed!.CpuName,
            AccentColor = Theme.Accent
        };
        _gpuGauge = new GaugeCard
        {
            Title = "GPU",
            SubTitle = "Temperatura de la tarjeta gráfica",
            AccentColor = Theme.Amber
        };
        _fanCard = new FanSummaryCard();

        _chartCard = new CardPanel { BackColor = Theme.Card };
        _chartTitle = MakeLabel("HISTORIAL TÉRMICO", Theme.Font(10.5f, FontStyle.Bold), Theme.Text);
        _chartHint = MakeLabel("Últimos 6 minutos", Theme.Font(8.5f), Theme.Muted);
        _cpuLegend = MakeLabel("● CPU", Theme.Font(8.5f, FontStyle.Bold), Theme.Accent);
        _gpuLegend = MakeLabel("● GPU", Theme.Font(8.5f, FontStyle.Bold), Theme.Amber);
        _chart = new SparkChart();
        _chartCard.Controls.AddRange(new Control[] { _chartTitle, _chartHint, _cpuLegend, _gpuLegend, _chart });

        _loadCard = new MetricCard { Title = "Carga de CPU", Glyph = "◉", AccentColor = Theme.Accent };
        _freqCard = new MetricCard { Title = "Frecuencia base", Glyph = "⚡", AccentColor = Theme.Purple };
        _ramCard = new MetricCard { Title = "Memoria RAM", Glyph = "▤", AccentColor = Theme.Blue };
        _guardCard = new MetricCard { Title = "Guardián térmico", Glyph = "⚠", AccentColor = Theme.Amber };
        _loadCard.Value = "—";
        _freqCard.Value = "—";
        _ramCard.Value = "—";
        _guardCard.Value = "—";
        _loadCard.Subtitle = $"{Environment.ProcessorCount} hilos lógicos";
        _freqCard.Subtitle = "Frecuencia nominal del procesador";

        Controls.AddRange(new Control[]
        {
            _cpuGauge, _gpuGauge, _fanCard, _chartCard, _loadCard, _freqCard, _ramCard, _guardCard
        });
        UpdateState(host.Controller.State);
    }

    private static Label MakeLabel(string text, Font font, Color color) => new()
    {
        Text = text,
        Font = font,
        ForeColor = color,
        BackColor = Theme.Card,
        AutoSize = true
    };

    public void UpdateData(SensorSnapshot snapshot, ThermalState state)
    {
        _frame = snapshot.Frame;
        _state = state;
        var frame = snapshot.Frame;
        _cpuGauge.Value = frame.CpuTemp;
        _gpuGauge.Value = frame.GpuTemp;
        _gpuGauge.SubTitle = string.IsNullOrWhiteSpace(frame.GpuName) ? "Temperatura de la tarjeta gráfica" : frame.GpuName;
        _chartHint.Text = $"Últimos 6 minutos · última lectura {snapshot.Timestamp:HH:mm:ss}";
        _fanCard.SetData(frame, state);

        _loadCard.Value = $"{frame.CpuLoad:0} %";
        _loadCard.Subtitle = $"{Environment.ProcessorCount} hilos lógicos";
        _freqCard.Value = frame.CpuFrequencyMhz is double mhz ? $"{mhz / 1000.0:0.00} GHz" : "—";
        _freqCard.Subtitle = "Frecuencia nominal del procesador";
        _ramCard.Value = frame.RamTotalGb > 0 ? $"{frame.RamUsedGb / frame.RamTotalGb * 100:0} %" : "—";
        _ramCard.Subtitle = frame.RamTotalGb > 0 ? $"{frame.RamUsedGb:0.0} de {frame.RamTotalGb:0.0} GB en uso" : "Memoria física en uso";
        UpdateGuardMetric(state);
        _chart.SetHistory(_host.Controller.History);
    }

    public void UpdateState(ThermalState state)
    {
        _state = state;
        _fanCard.SetData(_frame, state);
        UpdateGuardMetric(state);
    }

    private void UpdateGuardMetric(ThermalState state)
    {
        if (state.GuardActive)
        {
            _guardCard.Value = "ACTIVO";
            _guardCard.Subtitle = "Ventiladores forzados al 100 %";
            _guardCard.AccentColor = Theme.Red;
        }
        else if (state.GuardEnabled)
        {
            _guardCard.Value = $"{state.GuardThreshold} °C";
            _guardCard.Subtitle = $"Salida 100 % y liberación a {Math.Max(45, state.GuardThreshold - 8)} °C";
            _guardCard.AccentColor = Theme.Amber;
        }
        else
        {
            _guardCard.Value = "Desactivado";
            _guardCard.Subtitle = "Sin protección térmica automática";
            _guardCard.AccentColor = Theme.Faint;
        }
        _guardCard.Invalidate();
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (Width < 100 || Height < 100) return;
        var w = Width;
        var h = Height;
        var compact = h < 620;
        var gap = compact ? 10 : 16;
        var topHeight = compact ? 224 : 270;
        var metricsHeight = compact ? 86 : 96;
        var chartHeight = Math.Max(130, h - topHeight - metricsHeight - gap * 2);

        var gaugeWidth = Math.Clamp((int)(w * 0.27), 236, 316);
        _cpuGauge.SetBounds(0, 0, gaugeWidth, topHeight);
        _gpuGauge.SetBounds(gaugeWidth + gap, 0, gaugeWidth, topHeight);
        _fanCard.SetBounds((gaugeWidth + gap) * 2, 0, Math.Max(220, w - (gaugeWidth + gap) * 2), topHeight);

        _chartCard.SetBounds(0, topHeight + gap, w, chartHeight);
        _chartTitle.Location = new Point(20, 15);
        _chartHint.Location = new Point(_chartTitle.Right + 12, 18);
        _gpuLegend.Location = new Point(_chartCard.Width - 20 - _gpuLegend.Width, 18);
        _cpuLegend.Location = new Point(_gpuLegend.Left - 14 - _cpuLegend.Width, 18);
        _chart.SetBounds(8, 40, _chartCard.Width - 16, Math.Max(80, chartHeight - 48));

        var metricWidth = Math.Max(150, (w - gap * 3) / 4);
        var metricY = topHeight + gap + chartHeight + gap;
        _loadCard.SetBounds(0, metricY, metricWidth, metricsHeight);
        _freqCard.SetBounds(metricWidth + gap, metricY, metricWidth, metricsHeight);
        _ramCard.SetBounds((metricWidth + gap) * 2, metricY, metricWidth, metricsHeight);
        _guardCard.SetBounds((metricWidth + gap) * 3, metricY, Math.Max(150, w - (metricWidth + gap) * 3), metricsHeight);
    }
}
