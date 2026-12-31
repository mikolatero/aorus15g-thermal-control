using Aorus15GThermal.Core;
using Aorus15GThermal.UI;

namespace Aorus15GThermal.Views;

public sealed class ThermalTestView : UserControl
{
    private static readonly int[] Durations = { 30, 60, 180 };
    private static readonly string[] DurationLabels = { "30 segundos", "1 minuto", "3 minutos" };

    private readonly MainForm _host;
    private readonly CardPanel _controlCard;
    private readonly Label _title;
    private readonly Label _description;
    private readonly ThemedSelector _durationCombo;
    private readonly ThemedButton _startButton;
    private readonly ThemedButton _stopButton;
    private readonly ThemedButton _exportButton;
    private readonly ThemedProgressBar _progress;
    private readonly Label _hint;
    private readonly Label _phaseLabel;
    private readonly Label _countdownLabel;
    private readonly MetricCard _cpuNowCard;
    private readonly MetricCard _cpuPeakCard;
    private readonly MetricCard _frequencyCard;
    private readonly MetricCard _rpmCard;
    private readonly CardPanel _resultCard;
    private readonly Label _resultTitle;
    private readonly Label _verdictLabel;
    private readonly Label _detailLabel;
    private readonly System.Windows.Forms.Timer _liveTimer;
    private ThermalTestStatus _status = new();
    private double? _peakTempSeen;
    private double? _peakRpmSeen;
    private bool _wasActive;

    public ThermalTestView(MainForm host)
    {
        _host = host;
        BackColor = Theme.Bg;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);

        _controlCard = new CardPanel { BackColor = Theme.Card };
        _title = CardLabel("TEST DE SALUD TÉRMICA", Theme.Font(10.5f, FontStyle.Bold), Theme.Text);
        _description = CardLabel("Carga todos los núcleos de la CPU y mide temperaturas, RPM, frecuencia y enfriamiento. El guardián térmico sigue activo.", Theme.Font(8.5f), Theme.Muted);
        _durationCombo = new ThemedSelector();
        _durationCombo.AddItems(DurationLabels);
        var savedIndex = Array.IndexOf(Durations, host.Controller.SnapshotSettings().ThermalTestSeconds);
        _durationCombo.SelectedIndex = savedIndex >= 0 ? savedIndex : 1;
        _startButton = MakeButton("Iniciar test", ButtonKind.Primary, 150);
        _stopButton = MakeButton("Detener", ButtonKind.Danger, 110);
        _exportButton = MakeButton("Exportar CSV…", ButtonKind.Secondary, 160);
        _startButton.Click += async (_, _) => await StartTestAsync();
        _stopButton.Click += async (_, _) => await StopTestAsync();
        _exportButton.Click += async (_, _) => await ExportCsvAsync();
        _progress = new ThemedProgressBar();
        _hint = CardLabel("La detección de limitación térmica es orientativa: compara temperatura alta con caídas sostenidas de frecuencia.", Theme.Font(8f), Theme.Faint);
        _phaseLabel = CardLabel("Listo", Theme.Font(10.5f, FontStyle.Bold), Theme.Muted);
        _phaseLabel.TextAlign = ContentAlignment.MiddleRight;
        _countdownLabel = CardLabel("Sin test en curso", Theme.Font(8.75f), Theme.Muted);
        _countdownLabel.TextAlign = ContentAlignment.MiddleRight;
        _controlCard.Controls.AddRange(new Control[]
        {
            _title, _description, _durationCombo, _startButton, _stopButton, _exportButton,
            _progress, _hint, _phaseLabel, _countdownLabel
        });

        _cpuNowCard = new MetricCard { Title = "CPU ahora", Glyph = "◉", AccentColor = Theme.Accent };
        _cpuPeakCard = new MetricCard { Title = "CPU máxima", Glyph = "▲", AccentColor = Theme.Amber };
        _frequencyCard = new MetricCard { Title = "Frecuencia", Glyph = "⚡", AccentColor = Theme.Purple };
        _rpmCard = new MetricCard { Title = "RPM máximos", Glyph = "✣", AccentColor = Theme.Green };

        _resultCard = new CardPanel { BackColor = Theme.Card };
        _resultTitle = CardLabel("RESULTADO DEL TEST", Theme.Font(10.5f, FontStyle.Bold), Theme.Text);
        _verdictLabel = CardLabel("Sin test completado", Theme.Font(15f, FontStyle.Bold), Theme.Muted);
        _detailLabel = CardLabel(
            "Elige la duración y pulsa «Iniciar test». Durante la carga se bloquean los cambios de perfil.\n\n" +
            "El test calienta la CPU de forma intensiva. Mantén el portátil ventilado y no lo uses si sospechas que la refrigeración está averiada.",
            Theme.Font(9f), Theme.Muted);
        _detailLabel.Padding = new Padding(0, 4, 0, 0);
        _resultCard.Controls.AddRange(new Control[] { _resultTitle, _verdictLabel, _detailLabel });

        Controls.AddRange(new Control[]
        {
            _controlCard, _cpuNowCard, _cpuPeakCard, _frequencyCard, _rpmCard, _resultCard
        });

        _host.Controller.ThermalTestUpdated += OnThermalTestUpdated;
        _liveTimer = new System.Windows.Forms.Timer { Interval = 500 };
        _liveTimer.Tick += (_, _) => RefreshLive();
        _liveTimer.Start();
        ApplyStatus(_host.Controller.GetThermalTestStatus(), force: true);
    }

    private static Label CardLabel(string text, Font font, Color color) => new()
    {
        Text = text,
        Font = font,
        ForeColor = color,
        BackColor = Theme.Card,
        AutoEllipsis = true
    };

    private static ThemedButton MakeButton(string text, ButtonKind kind, int width) => new()
    {
        Text = text,
        Kind = kind,
        Font = Theme.Font(9f, FontStyle.Bold),
        CornerRadius = 9,
        SurfaceColor = Theme.Card,
        Width = width
    };

    private void OnThermalTestUpdated(ThermalTestStatus status)
    {
        if (IsDisposed || !IsHandleCreated) return;
        if (InvokeRequired)
        {
            try { BeginInvoke(new Action<ThermalTestStatus>(OnThermalTestUpdated), status); } catch { }
            return;
        }
        ApplyStatus(status, force: false);
    }

    private void RefreshLive()
    {
        if (IsDisposed) return;
        if (_host.Controller.IsThermalTestActive)
        {
            var status = _host.Controller.GetThermalTestStatus();
            ApplyStatus(status, force: true);
        }
    }

    private async Task StartTestAsync()
    {
        var index = Math.Clamp(_durationCombo.SelectedIndex, 0, Durations.Length - 1);
        await _host.StartThermalTestAsync(Durations[index]);
    }

    private async Task StopTestAsync()
    {
        await _host.StopThermalTestAsync();
    }

    private async Task ExportCsvAsync()
    {
        var result = _host.Controller.CurrentThermalTestResult;
        if (result is null)
        {
            _host.ShowToast("Todavía no hay ningún resultado que exportar.", LogLevel.Info);
            return;
        }
        using var dialog = new SaveFileDialog
        {
            Title = "Exportar resultado del test térmico",
            Filter = "Valores separados por punto y coma (*.csv)|*.csv",
            FileName = $"TestTermico-AORUS15G-{DateTime.Now:yyyyMMdd-HHmm}.csv",
            OverwritePrompt = true
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            var path = dialog.FileName;
            var csv = ThermalTestCsv.Build(result);
            await Task.Run(() => File.WriteAllText(path, csv, new System.Text.UTF8Encoding(true)));
            _host.ShowToast("CSV exportado: " + path, LogLevel.Success);
        }
        catch (Exception ex)
        {
            _host.ShowToast("No se pudo exportar el CSV: " + ex.Message, LogLevel.Error);
        }
    }

    private void ApplyStatus(ThermalTestStatus status, bool force)
    {
        _status = status;
        var sample = status.LatestSample;
        var active = status.IsActive;
        if (active && !_wasActive)
        {
            _peakTempSeen = null;
            _peakRpmSeen = null;
        }
        _wasActive = active;
        if (sample is not null)
        {
            if (sample.CpuTemp is double temp) _peakTempSeen = _peakTempSeen is double p ? Math.Max(p, temp) : temp;
            foreach (var rpm in new[] { sample.Fan1Rpm, sample.Fan2Rpm })
                if (rpm is double value) _peakRpmSeen = _peakRpmSeen is double p ? Math.Max(p, value) : value;
        }
        var result = status.Result;
        var live = _host.Controller.Snapshot?.Frame;

        var phaseColor = status.Phase switch
        {
            ThermalTestPhase.Loading => Theme.Accent,
            ThermalTestPhase.Cooling => Theme.Amber,
            ThermalTestPhase.Completed => Theme.Green,
            ThermalTestPhase.Cancelled => Theme.Amber,
            _ => Theme.Muted
        };
        _progress.AccentColor = phaseColor;
        _progress.Value = status.Progress;
        _phaseLabel.Text = status.Phase switch
        {
            ThermalTestPhase.Loading => "CARGANDO CPU…",
            ThermalTestPhase.Cooling => "ENFRIANDO…",
            ThermalTestPhase.Completed => "TEST COMPLETADO",
            ThermalTestPhase.Cancelled => "TEST CANCELADO",
            ThermalTestPhase.Failed => "ERROR",
            _ => "Listo"
        };
        _phaseLabel.ForeColor = phaseColor;
        _countdownLabel.Text = status.Phase switch
        {
            ThermalTestPhase.Loading => $"{Math.Ceiling(status.RemainingSeconds):0} s restantes",
            ThermalTestPhase.Cooling => $"Enfriamiento · {Math.Ceiling(status.RemainingSeconds):0} s",
            ThermalTestPhase.Completed => result is not null ? $"{result.FinishedAt:HH:mm:ss}" : "Finalizado",
            ThermalTestPhase.Cancelled => "Cancelado",
            _ => "Sin test en curso"
        };

        _durationCombo.Enabled = !active;
        _startButton.Enabled = !active;
        _stopButton.Enabled = active;
        _exportButton.Enabled = result is not null && !active;

        var cpuTemp = sample?.CpuTemp ?? live?.CpuTemp ?? result?.EndCpuTemp;
        _cpuNowCard.Value = cpuTemp is double now ? $"{now:0.0} °C" : "—";
        _cpuNowCard.Subtitle = result is not null && !active ? "Última temperatura registrada" : "Temperatura actual de CPU";
        _cpuNowCard.Invalidate();

        var peak = result?.PeakCpuTemp ?? _peakTempSeen;
        _cpuPeakCard.Value = peak is double peakValue ? $"{peakValue:0.0} °C" : "—";
        _cpuPeakCard.Subtitle = result is not null && !active ? "Pico durante el test" : "Pico observado";
        _cpuPeakCard.Invalidate();

        var frequency = sample?.CpuFrequencyMhz;
        _frequencyCard.Value = frequency is double f ? $"{f / 1000.0:0.00} GHz" : "—";
        _frequencyCard.Subtitle = live?.CpuMaxMhz is double maxFreq
            ? $"Actual · máximo notificado {maxFreq / 1000.0:0.00} GHz"
            : "Frecuencia actual de CPU";
        _frequencyCard.Invalidate();

        var peakRpm = result?.PeakFanRpm ?? _peakRpmSeen;
        _rpmCard.Value = peakRpm is double rpmValue ? $"{rpmValue:0}" : "—";
        _rpmCard.Subtitle = "Mayor RPM de CPU o GPU durante el test";
        _rpmCard.Invalidate();

        if (result is not null)
        {
            _verdictLabel.Text = result.Verdict;
            _verdictLabel.ForeColor = result.Verdict switch
            {
                "Muy bueno" or "Correcto" => Theme.Green,
                "Temperatura alta" => Theme.Amber,
                "Revisar refrigeración" => Theme.Red,
                "Cancelado" => Theme.Amber,
                _ => Theme.Muted
            };
            _detailLabel.Text = BuildDetail(result);
            _detailLabel.ForeColor = Theme.Text;
        }
        else if (active)
        {
            _verdictLabel.Text = status.Phase == ThermalTestPhase.Loading ? "Test en curso" : "Midiendo enfriamiento";
            _verdictLabel.ForeColor = Theme.Accent;
            _detailLabel.Text = "El resultado aparecerá cuando termine la carga y el enfriamiento.\n\n" +
                "Durante la carga se generan hilos de cálculo en todos los núcleos. No cierres la tapa ni desconectes la alimentación.";
            _detailLabel.ForeColor = Theme.Muted;
        }
        else if (!force && _verdictLabel.Text == "Sin test completado")
        {
            _detailLabel.ForeColor = Theme.Muted;
        }
    }

    private static string BuildDetail(ThermalTestResult result)
    {
        var cancelled = result.Phase == ThermalTestPhase.Cancelled;
        var throttle = cancelled
            ? "no determinada (test cancelado)"
            : !result.FrequencyAvailable
                ? "no determinada (sin frecuencia)"
                : result.ThrottlingDetected ? $"{result.ThrottleSeconds:0.0} s detectados" : "no detectada";
        var cooldownText = cancelled && result.CooldownSeconds <= 0 ? "—" : $"{result.CooldownSeconds:0.0} s";
        var lines = new List<string>
        {
            $"Inicio {result.StartCpuTemp?.ToString("0.0") ?? "—"} °C · Pico {result.PeakCpuTemp?.ToString("0.0") ?? "—"} °C · Media en carga {result.AverageLoadCpuTemp?.ToString("0.0") ?? "—"} °C",
            $"RPM máximos {result.PeakFanRpm?.ToString("0") ?? "—"} · Frecuencia {result.MaxCpuFrequencyMhz?.ToString("0") ?? "—"} MHz máx. / {result.MinCpuFrequencyMhzUnderLoad?.ToString("0") ?? "—"} MHz mín. en carga",
            $"Limitación térmica: {throttle} · Enfriamiento: {cooldownText} · Carga configurada: {result.Options.LoadDurationSeconds} s",
            $"Perfil durante el test: {result.Profile}",
            "",
            result.Notes
        };
        return string.Join(Environment.NewLine, lines);
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (Width < 500 || Height < 400) return;
        const int gap = 12;
        const int topHeight = 154;
        const int metricsHeight = 92;
        _controlCard.SetBounds(0, 0, Width, topHeight);
        var w = Width;
        _title.SetBounds(20, 12, 320, 24);
        _description.SetBounds(20, 35, w - 40, 20);
        _durationCombo.SetBounds(20, 66, 140, 32);
        _startButton.SetBounds(170, 63, 140, 38);
        _stopButton.SetBounds(320, 63, 110, 38);
        _exportButton.SetBounds(440, 63, 160, 38);
        _phaseLabel.SetBounds(Math.Max(610, w - 260), 58, 240, 24);
        _countdownLabel.SetBounds(Math.Max(610, w - 260), 84, 240, 22);
        _progress.SetBounds(20, 114, w - 40, 12);
        _hint.SetBounds(20, 132, w - 40, 16);

        var cardGap = gap;
        var cardWidth = Math.Max(140, (w - cardGap * 3) / 4);
        var metricsY = topHeight + gap;
        _cpuNowCard.SetBounds(0, metricsY, cardWidth, metricsHeight);
        _cpuPeakCard.SetBounds(cardWidth + cardGap, metricsY, cardWidth, metricsHeight);
        _frequencyCard.SetBounds((cardWidth + cardGap) * 2, metricsY, cardWidth, metricsHeight);
        _rpmCard.SetBounds((cardWidth + cardGap) * 3, metricsY, Math.Max(140, w - (cardWidth + cardGap) * 3), metricsHeight);

        var resultY = metricsY + metricsHeight + gap;
        var resultHeight = Math.Max(180, Height - resultY);
        _resultCard.SetBounds(0, resultY, w, resultHeight);
        _resultTitle.SetBounds(20, 14, w - 40, 24);
        _verdictLabel.SetBounds(20, 40, w - 40, 34);
        _detailLabel.SetBounds(20, 76, w - 40, Math.Max(60, resultHeight - 92));
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            try { _host.Controller.ThermalTestUpdated -= OnThermalTestUpdated; } catch { }
            _liveTimer?.Stop();
            _liveTimer?.Dispose();
        }
        base.Dispose(disposing);
    }
}
