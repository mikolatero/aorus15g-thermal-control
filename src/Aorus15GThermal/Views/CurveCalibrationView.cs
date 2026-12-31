using Aorus15GThermal.Core;
using Aorus15GThermal.UI;

namespace Aorus15GThermal.Views;

public sealed class CurveCalibrationView : UserControl
{
    private static readonly int[] Targets = { 70, 75, 80, 85 };
    private static readonly int[] StageSeconds = { 20, 30, 45, 60 };
    private static readonly string[] DurationLabels =
    {
        "Fases de 20 s", "Fases de 30 s", "Fases de 45 s", "Fases de 60 s"
    };
    private static readonly int[] StageLoads = { 25, 50, 75, 100 };

    private readonly MainForm _host;
    private readonly CardPanel _controlCard;
    private readonly Label _title;
    private readonly Label _description;
    private readonly ThemedSelector _targetCombo;
    private readonly ThemedSelector _durationCombo;
    private readonly ThemedButton _startButton;
    private readonly ThemedButton _stopButton;
    private readonly ThemedProgressBar _progress;
    private readonly Label _hint;
    private readonly Label _phaseLabel;
    private readonly Label _remainingLabel;
    private readonly MetricCard _cpuCard;
    private readonly MetricCard _gpuCard;
    private readonly MetricCard _controlCardMetric;
    private readonly MetricCard _fanCard;
    private readonly CardPanel _curveCard;
    private readonly Label _curveTitle;
    private readonly Label _curveHint;
    private readonly CurveEditor _preview;
    private readonly Label _curvePointsLabel;
    private readonly CardPanel _resultCard;
    private readonly Label _resultTitle;
    private readonly Label _verdictLabel;
    private readonly Label _detailLabel;
    private readonly ThemedButton _undoButton;
    private readonly System.Windows.Forms.Timer _liveTimer;
    private CurveCalibrationStatus _status = new();
    private IReadOnlyList<CurvePoint>? _previousCurve;
    private bool _syncing;
    private bool _wasActive;

    public CurveCalibrationView(MainForm host)
    {
        _host = host;
        BackColor = Theme.Bg;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);

        _controlCard = new CardPanel { BackColor = Theme.Card };
        _title = CardLabel("CALIBRACIÓN DE CURVA", Theme.Font(10.5f, FontStyle.Bold), Theme.Text);
        _description = CardLabel(
            "Sube la carga de CPU por fases y busca la velocidad mínima que mantiene el objetivo. " +
            "La curva usa la temperatura mayor entre CPU y GPU.",
            Theme.Font(8.5f), Theme.Muted);
        _targetCombo = new ThemedSelector();
        _targetCombo.AddItems(Targets.Select(t => $"Objetivo {t} °C").ToArray());
        _durationCombo = new ThemedSelector();
        _durationCombo.AddItems(DurationLabels);
        var settings = host.Controller.SnapshotSettings();
        _syncing = true;
        var targetIndex = Array.IndexOf(Targets, settings.CurveCalibrationTargetC);
        _targetCombo.SelectedIndex = targetIndex >= 0 ? targetIndex : 2;
        var durationIndex = Array.IndexOf(StageSeconds, settings.CurveCalibrationStageSeconds);
        _durationCombo.SelectedIndex = durationIndex >= 0 ? durationIndex : 1;
        _syncing = false;
        _targetCombo.SelectedIndexChanged += (_, _) => OnPreferenceChanged();
        _durationCombo.SelectedIndexChanged += (_, _) => OnPreferenceChanged();
        _startButton = MakeButton("Iniciar calibración", ButtonKind.Primary, 180);
        _stopButton = MakeButton("Detener", ButtonKind.Danger, 100);
        _startButton.Click += async (_, _) => await StartAsync();
        _stopButton.Click += async (_, _) => await _host.StopCurveCalibrationAsync();
        _progress = new ThemedProgressBar();
        _hint = CardLabel(
            "Para incluir el calor de la GPU, mantén tu juego o un benchmark de GPU en marcha: la app no genera " +
            "carga de GPU propia. El guardián térmico sigue activo.",
            Theme.Font(8f), Theme.Faint);
        _phaseLabel = CardLabel("Lista", Theme.Font(10.5f, FontStyle.Bold), Theme.Muted);
        _phaseLabel.TextAlign = ContentAlignment.MiddleRight;
        _remainingLabel = CardLabel("Sin calibración en curso", Theme.Font(8.75f), Theme.Muted);
        _remainingLabel.TextAlign = ContentAlignment.MiddleRight;
        _controlCard.Controls.AddRange(new Control[]
        {
            _title, _description, _targetCombo, _durationCombo, _startButton, _stopButton,
            _progress, _hint, _phaseLabel, _remainingLabel
        });

        _cpuCard = new MetricCard { Title = "CPU ahora", Glyph = "◉", AccentColor = Theme.Accent };
        _gpuCard = new MetricCard { Title = "GPU ahora", Glyph = "▣", AccentColor = Theme.Purple };
        _controlCardMetric = new MetricCard { Title = "Control", Glyph = "◎", AccentColor = Theme.Amber };
        _fanCard = new MetricCard { Title = "Ventilador", Glyph = "✣", AccentColor = Theme.Green };

        _curveCard = new CardPanel { BackColor = Theme.Card };
        _curveTitle = CardLabel("CURVA PROPUESTA", Theme.Font(10.5f, FontStyle.Bold), Theme.Text);
        _curveHint = CardLabel(
            "Temperatura → velocidad mínima medida en cada fase. Se actualiza al cerrar cada fase.",
            Theme.Font(8.25f), Theme.Muted);
        _preview = new CurveEditor { ReadOnly = true, MinimumSize = new Size(200, 140), BackColor = Theme.Card };
        _preview.SetPoints(settings.Curve);
        _curvePointsLabel = CardLabel(string.Empty, Theme.Font(8.25f), Theme.Accent);
        _curveCard.Controls.AddRange(new Control[] { _curveTitle, _curveHint, _preview, _curvePointsLabel });

        _resultCard = new CardPanel { BackColor = Theme.Card };
        _resultTitle = CardLabel("RESULTADO", Theme.Font(10.5f, FontStyle.Bold), Theme.Text);
        _verdictLabel = CardLabel("Sin calibración completada", Theme.Font(13.5f, FontStyle.Bold), Theme.Muted);
        _detailLabel = CardLabel(
            "Elige el objetivo y la duración, y pulsa «Iniciar calibración».\n\n" +
            "La curva se aplica y se guarda automáticamente al terminar. La calibración es una carga intensiva " +
            "de CPU: mantén el portátil ventilado y con la alimentación conectada.",
            Theme.Font(8.5f), Theme.Muted);
        _detailLabel.Padding = new Padding(0, 3, 0, 0);
        _undoButton = MakeButton("Restaurar curva anterior", ButtonKind.Secondary, 220);
        _undoButton.Enabled = false;
        _undoButton.Click += async (_, _) => await UndoAsync();
        _resultCard.Controls.AddRange(new Control[]
        {
            _resultTitle, _verdictLabel, _detailLabel, _undoButton
        });

        Controls.AddRange(new Control[]
        {
            _controlCard, _cpuCard, _gpuCard, _controlCardMetric, _fanCard, _curveCard, _resultCard
        });

        _host.Controller.CurveCalibrationUpdated += OnCurveCalibrationUpdated;
        _liveTimer = new System.Windows.Forms.Timer { Interval = 500 };
        _liveTimer.Tick += (_, _) => RefreshLive();
        _liveTimer.Start();
        ApplyStatus(_host.Controller.GetCurveCalibrationStatus(), force: true, fromEvent: false);
        UpdateState(_host.Controller.State);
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

    private int SelectedTarget => Targets[Math.Clamp(_targetCombo.SelectedIndex, 0, Targets.Length - 1)];
    private int SelectedSeconds => StageSeconds[Math.Clamp(_durationCombo.SelectedIndex, 0, StageSeconds.Length - 1)];

    private void OnPreferenceChanged()
    {
        if (_syncing) return;
        _host.UpdateCalibrationPreferences(SelectedTarget, SelectedSeconds);
        if (!_wasActive && _host.Controller.CurrentCurveCalibrationResult is null)
            UpdateTargetCard(_host.Controller.Snapshot?.Frame);
    }

    private void OnCurveCalibrationUpdated(CurveCalibrationStatus status)
    {
        if (IsDisposed || !IsHandleCreated) return;
        if (InvokeRequired)
        {
            try { BeginInvoke(new Action<CurveCalibrationStatus>(OnCurveCalibrationUpdated), status); } catch { }
            return;
        }
        ApplyStatus(status, force: false, fromEvent: true);
    }

    private void RefreshLive()
    {
        if (IsDisposed) return;
        if (_host.Controller.IsCurveCalibrationActive)
        {
            ApplyStatus(_host.Controller.GetCurveCalibrationStatus(), force: true, fromEvent: false);
            return;
        }

        var frame = _host.Controller.Snapshot?.Frame;
        if (frame is null) return;
        _cpuCard.Value = frame.CpuTemp is double cpu ? $"{cpu:0.0} °C" : "—";
        _cpuCard.Subtitle = "Temperatura actual de CPU";
        _cpuCard.Invalidate();
        _gpuCard.Value = frame.GpuTemp is double gpu ? $"{gpu:0.0} °C" : "—";
        _gpuCard.Subtitle = frame.GpuTemp is null ? "GPU sin temperatura fiable" : "Temperatura actual de GPU";
        _gpuCard.Invalidate();
        UpdateTargetCard(frame);
        _fanCard.Value = _host.Controller.State.EffectivePercent is int pct ? $"{pct} %" : "—";
        _fanCard.Subtitle = "Velocidad aplicada ahora";
        _fanCard.Invalidate();
    }

    private async Task StartAsync()
    {
        var options = new CurveCalibrationOptions
        {
            TargetTemperatureC = SelectedTarget,
            LoadSteps = StageLoads.ToArray(),
            SecondsPerStage = SelectedSeconds,
            ToleranceC = 2.0,
            ExtensionSeconds = 6,
            MaxExtensionSeconds = 30
        };
        await _host.StartCurveCalibrationAsync(options);
    }

    private async Task UndoAsync()
    {
        if (_previousCurve is null || _previousCurve.Count < FanMath.MinCurvePoints) return;
        _host.Controller.UpdateCurve(_previousCurve);
        await _host.ApplyFanModeAsync(FanMode.Curve);
        _host.PersistSettings();
        _preview.SetPoints(_previousCurve);
        _undoButton.Enabled = false;
        _host.ShowToast("Curva anterior restaurada y guardada.", LogLevel.Success);
    }

    private void ApplyStatus(CurveCalibrationStatus status, bool force, bool fromEvent)
    {
        _status = status;
        var active = status.IsActive;
        if (active && !_wasActive)
        {
            _previousCurve = null;
            _undoButton.Enabled = false;
        }
        _wasActive = active;
        var live = _host.Controller.Snapshot?.Frame;
        var target = active ? status.Options.TargetTemperatureC : SelectedTarget;
        var state = _host.Controller.State;

        var color = status.Phase switch
        {
            CurveCalibrationPhase.Loading => Theme.Accent,
            CurveCalibrationPhase.Completed => Theme.Green,
            CurveCalibrationPhase.Cancelled => Theme.Amber,
            CurveCalibrationPhase.Failed => Theme.Amber,
            _ => Theme.Muted
        };
        _progress.AccentColor = color;
        _progress.Value = status.Progress;
        _phaseLabel.ForeColor = color;
        _phaseLabel.Text = status.Phase switch
        {
            CurveCalibrationPhase.Loading => status.StageLabel.ToUpperInvariant(),
            CurveCalibrationPhase.Completed => "CALIBRACIÓN COMPLETADA",
            CurveCalibrationPhase.Cancelled => "CALIBRACIÓN CANCELADA",
            CurveCalibrationPhase.Failed => "CALIBRACIÓN NO COMPLETADA",
            _ => "Lista"
        };
        _remainingLabel.Text = status.Phase switch
        {
            CurveCalibrationPhase.Loading =>
                $"{FormatDuration(status.TotalRemainingSeconds)} restantes aprox.",
            CurveCalibrationPhase.Completed when status.Result is not null => $"{status.Result.FinishedAt:HH:mm:ss}",
            CurveCalibrationPhase.Cancelled => "Curva sin cambios",
            CurveCalibrationPhase.Failed => "Perfil Normal restaurado",
            _ => "Sin calibración en curso"
        };

        _targetCombo.Enabled = !active;
        _durationCombo.Enabled = !active;
        _stopButton.Enabled = active;
        _startButton.Enabled = !active && (state.FirmwareAvailable || _host.IsDemo) &&
                              !state.ThermalTestActive &&
                              !state.HotkeyOverride &&
                              !state.GuardActive && !_host.IsBusy;

        var cpu = status.LatestCpuTempC ?? live?.CpuTemp;
        var gpu = status.LatestGpuTempC ?? live?.GpuTemp;
        var control = status.LatestTemperatureC ?? live?.MaxTemp;
        _cpuCard.Value = cpu is double c ? $"{c:0.0} °C" : "—";
        _cpuCard.Subtitle = "Temperatura actual de CPU";
        _cpuCard.Invalidate();
        _gpuCard.Value = gpu is double g ? $"{g:0.0} °C" : "—";
        _gpuCard.Subtitle = gpu is null ? "GPU sin temperatura fiable" : "Temperatura actual de GPU";
        _gpuCard.Invalidate();
        UpdateTargetCard(live, control, target);

        _fanCard.Value = active
            ? $"{status.FanPercent} %"
            : _host.Controller.State.EffectivePercent is int pct ? $"{pct} %" : "—";
        _fanCard.Subtitle = active
            ? $"Carga de CPU {status.CurrentLoadPercent} %"
            : "Velocidad aplicada ahora";
        _fanCard.Invalidate();

        if (status.Result is { } result)
        {
            _verdictLabel.Text = result.Verdict;
            _verdictLabel.ForeColor = result.Phase switch
            {
                CurveCalibrationPhase.Completed => Theme.Green,
                CurveCalibrationPhase.Cancelled => Theme.Amber,
                _ => Theme.Amber
            };
            _detailLabel.Text = BuildDetail(result);
            _detailLabel.ForeColor = Theme.Text;
            if (result.Phase == CurveCalibrationPhase.Completed && result.FinalCurve.Count >= FanMath.MinCurvePoints)
            {
                _previousCurve = result.PreviousCurve;
                _preview.SetPoints(result.FinalCurve);
                _curvePointsLabel.Text = DescribeCurve(result.FinalCurve, result.Options.TargetTemperatureC);
                _undoButton.Enabled = _previousCurve.Count >= FanMath.MinCurvePoints;
            }
            else if (fromEvent)
            {
                _previousCurve = null;
                _preview.SetPoints(_host.Controller.SnapshotSettings().Curve);
                _curvePointsLabel.Text = DescribeCurve(_host.Controller.SnapshotSettings().Curve, SelectedTarget);
                _undoButton.Enabled = false;
            }
        }
        else if (active)
        {
            _verdictLabel.Text = "Calibración en curso";
            _verdictLabel.ForeColor = Theme.Accent;
            _detailLabel.Text =
                "La app está buscando la velocidad mínima que mantiene la temperatura de control en el objetivo. " +
                "No cierres la tapa ni cambies de perfil mientras dura.\n\n" +
                "La curva se aplicará y se guardará automáticamente cuando termine la última fase.";
            _detailLabel.ForeColor = Theme.Muted;
            var points = status.ProvisionalCurve.Count >= FanMath.MinCurvePoints
                ? status.ProvisionalCurve
                : _host.Controller.SnapshotSettings().Curve;
            _preview.SetPoints(points);
            _curvePointsLabel.Text = DescribeCurve(points, target) +
                                     (status.ProvisionalCurve.Count >= FanMath.MinCurvePoints
                                         ? " · provisional"
                                         : " · curva actual");
        }
        else if (!force && _verdictLabel.Text == "Sin calibración completada")
        {
            _detailLabel.ForeColor = Theme.Muted;
        }
    }

    private void UpdateTargetCard(SensorFrame? live, double? control = null, double? target = null)
    {
        var selectedTarget = target ?? SelectedTarget;
        var value = control ?? live?.MaxTemp ?? _status.LatestTemperatureC;
        _controlCardMetric.Title = "Control";
        _controlCardMetric.Value = value is double v ? $"{v:0.0} °C" : "—";
        _controlCardMetric.Subtitle = value is double current
            ? $"Objetivo {selectedTarget:0} °C · margen {selectedTarget - current:+0.0;-0.0;0.0} °C"
            : $"Objetivo {selectedTarget:0} °C · la mayor de CPU y GPU";
        _controlCardMetric.Invalidate();
    }

    private static string DescribeCurve(IReadOnlyList<CurvePoint> points, double target)
    {
        var curve = FanMath.SanitizeCurve(points);
        return $"{curve.Count} puntos · objetivo {target:0} °C · " +
               string.Join(" · ", curve.Select(p => $"{p.Temperature}°→{p.Percent}%"));
    }

    private static string BuildDetail(CurveCalibrationResult result)
    {
        var lines = new List<string>
        {
            $"Objetivo {result.Options.TargetTemperatureC:0} °C · CPU máx " +
            $"{FormatTemp(result.PeakCpuTempC)} · GPU máx {FormatTemp(result.PeakGpuTempC)}"
        };
        foreach (var stage in result.Stages)
        {
            lines.Add(
                $"{stage.LoadPercent} % CPU → {stage.FanPercent} % ventilador · " +
                $"{FormatTemp(stage.TemperatureC)}{(stage.Met ? string.Empty : " (sin alcanzar)")}");
        }
        if (result.Phase == CurveCalibrationPhase.Completed)
            lines.Add(
                $"Curva aplicada: {result.FinalCurve.Count} puntos. Usa «Restaurar curva anterior» para deshacer.");
        else if (result.Phase == CurveCalibrationPhase.Cancelled)
            lines.Add("Se restauró el perfil que estaba activo antes de calibrar.");
        else
            lines.Add("No se aplicó ninguna curva nueva; se restauró Normal por seguridad.");
        lines.Add(result.Notes);
        return string.Join(Environment.NewLine, lines);
    }

    private static string FormatTemp(double? value) => value is double v ? $"{v:0.0} °C" : "—";

    private static string FormatDuration(double seconds)
    {
        var total = Math.Max(0, (int)Math.Ceiling(seconds));
        return total >= 60 ? $"{total / 60} min {total % 60:00} s" : $"{total} s";
    }

    public void UpdateState(ThermalState state)
    {
        if (IsDisposed) return;
        var active = state.CurveCalibrationActive;
        _stopButton.Enabled = active;
        if (!active)
        {
            _startButton.Enabled = (state.FirmwareAvailable || _host.IsDemo) &&
                                   !state.ThermalTestActive &&
                                   !state.HotkeyOverride &&
                                   !state.GuardActive && !_host.IsBusy;
        }
        else
        {
            _startButton.Enabled = false;
        }
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (Width < 500 || Height < 400) return;
        const int gap = 12;
        const int topHeight = 184;
        const int metricsHeight = 92;
        var w = Width;
        _controlCard.SetBounds(0, 0, w, topHeight);
        _title.SetBounds(20, 12, 340, 24);
        _description.SetBounds(20, 35, w - 40, 36);
        _targetCombo.SetBounds(20, 78, 140, 32);
        _durationCombo.SetBounds(170, 78, 160, 32);
        _startButton.SetBounds(340, 75, 180, 38);
        _stopButton.SetBounds(530, 75, 100, 38);
        _phaseLabel.SetBounds(Math.Max(650, w - 250), 66, 240, 24);
        _remainingLabel.SetBounds(Math.Max(650, w - 250), 92, 240, 22);
        _progress.SetBounds(20, 124, w - 40, 12);
        _hint.SetBounds(20, 144, w - 40, 34);

        var cardWidth = Math.Max(140, (w - gap * 3) / 4);
        var metricsY = topHeight + gap;
        _cpuCard.SetBounds(0, metricsY, cardWidth, metricsHeight);
        _gpuCard.SetBounds(cardWidth + gap, metricsY, cardWidth, metricsHeight);
        _controlCardMetric.SetBounds((cardWidth + gap) * 2, metricsY, cardWidth, metricsHeight);
        _fanCard.SetBounds((cardWidth + gap) * 3, metricsY, Math.Max(140, w - (cardWidth + gap) * 3), metricsHeight);

        var resultY = metricsY + metricsHeight + gap;
        var resultHeight = Math.Max(180, Height - resultY);
        var leftWidth = Math.Clamp((int)(w * 0.56), 420, w - 320);
        var rightWidth = Math.Max(300, w - leftWidth - gap);
        _curveCard.SetBounds(0, resultY, leftWidth, resultHeight);
        _resultCard.SetBounds(leftWidth + gap, resultY, rightWidth, resultHeight);
        _curveTitle.SetBounds(20, 12, leftWidth - 40, 24);
        _curveHint.SetBounds(20, 35, leftWidth - 40, 20);
        _preview.SetBounds(10, 60, leftWidth - 20, Math.Max(120, resultHeight - 110));
        _curvePointsLabel.SetBounds(20, resultHeight - 36, leftWidth - 40, 22);
        _resultTitle.SetBounds(20, 12, rightWidth - 40, 24);
        _verdictLabel.SetBounds(20, 38, rightWidth - 40, 30);
        _detailLabel.SetBounds(20, 72, rightWidth - 40, Math.Max(80, resultHeight - 132));
        _undoButton.SetBounds(20, resultHeight - 50, rightWidth - 40, 36);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            try { _host.Controller.CurveCalibrationUpdated -= OnCurveCalibrationUpdated; } catch { }
            _liveTimer?.Stop();
            _liveTimer?.Dispose();
        }
        base.Dispose(disposing);
    }
}
