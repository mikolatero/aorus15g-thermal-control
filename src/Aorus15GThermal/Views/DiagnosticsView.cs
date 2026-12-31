using System.Text;
using Aorus15GThermal.Core;
using Aorus15GThermal.UI;

namespace Aorus15GThermal.Views;

public sealed class DiagnosticsView : UserControl
{
    private readonly MainForm _host;
    private readonly CardPanel _reportCard;
    private readonly TextBox _reportBox;
    private readonly ThemedButton _refreshButton;
    private readonly ThemedButton _exportButton;
    private readonly ThemedButton _copyButton;
    private bool _loading;
    private bool _activatedOnce;

    public DiagnosticsView(MainForm host)
    {
        _host = host;
        BackColor = Theme.Bg;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);

        _refreshButton = new ThemedButton { Text = "Actualizar diagnóstico", Kind = ButtonKind.Primary, Font = Theme.Font(9f, FontStyle.Bold), SurfaceColor = Theme.Bg };
        _exportButton = new ThemedButton { Text = "Exportar informe…", Kind = ButtonKind.Secondary, Font = Theme.Font(9f, FontStyle.Bold), SurfaceColor = Theme.Bg };
        _copyButton = new ThemedButton { Text = "Copiar informe", Kind = ButtonKind.Secondary, Font = Theme.Font(9f, FontStyle.Bold), SurfaceColor = Theme.Bg };
        _refreshButton.Click += async (_, _) => await RefreshReportAsync();
        _exportButton.Click += async (_, _) => await ExportReportAsync();
        _copyButton.Click += (_, _) => CopyReport();

        _reportCard = new CardPanel { BackColor = Theme.Plot, FillColor = Theme.Plot, BorderColor = Theme.Border };
        _reportBox = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            WordWrap = true,
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Plot,
            ForeColor = Color.FromArgb(203, 217, 232),
            Font = Theme.MonoFont(8.5f),
            HideSelection = false,
            ShortcutsEnabled = true,
            Text = "Abriendo diagnóstico…"
        };
        _reportCard.Controls.Add(_reportBox);
        Controls.AddRange(new Control[] { _refreshButton, _exportButton, _copyButton, _reportCard });
    }

    public void OnActivated()
    {
        if (!_activatedOnce || !_loading)
        {
            _activatedOnce = true;
            _ = RefreshReportAsync();
        }
    }

    private async Task RefreshReportAsync()
    {
        if (_loading) return;
        _loading = true;
        _refreshButton.Enabled = false;
        _reportBox.Text = "Generando diagnóstico…\r\nConsultando WMI, sensores y registro. Puede tardar unos segundos.";
        try
        {
            var report = await Task.Run(() => DiagnosticsReportBuilder.Build(_host));
            if (!IsDisposed) _reportBox.Text = report.Replace("\r\n", "\n").Replace("\n", "\r\n");
            _reportBox.SelectionStart = 0;
            _reportBox.SelectionLength = 0;
        }
        catch (Exception ex)
        {
            _reportBox.Text = "No se pudo generar el diagnóstico:\r\n" + ex;
        }
        finally
        {
            _loading = false;
            if (!IsDisposed) _refreshButton.Enabled = true;
        }
    }

    private async Task ExportReportAsync()
    {
        using var dialog = new SaveFileDialog
        {
            Title = "Exportar informe de diagnóstico",
            Filter = "Archivo de texto (*.txt)|*.txt",
            FileName = $"Informe-AORUS15G-{DateTime.Now:yyyyMMdd-HHmm}.txt",
            OverwritePrompt = true
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            var path = dialog.FileName;
            var text = _reportBox.Text;
            await Task.Run(() => File.WriteAllText(path, text, new UTF8Encoding(false)));
            _host.ShowToast("Informe exportado: " + path, LogLevel.Success);
        }
        catch (Exception ex)
        {
            _host.ShowToast("No se pudo exportar el informe: " + ex.Message, LogLevel.Error);
        }
    }

    private void CopyReport()
    {
        try
        {
            Clipboard.SetText(_reportBox.Text);
            _host.ShowToast("Informe copiado al portapapeles.", LogLevel.Success);
        }
        catch (Exception ex)
        {
            _host.ShowToast("No se pudo copiar: " + ex.Message, LogLevel.Warning);
        }
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (Width < 300 || Height < 200) return;
        _refreshButton.SetBounds(0, 0, 170, 38);
        _exportButton.SetBounds(180, 0, 160, 38);
        _copyButton.SetBounds(350, 0, 140, 38);
        _reportCard.SetBounds(0, 50, Width, Math.Max(120, Height - 50));
        _reportBox.SetBounds(16, 16, Math.Max(80, _reportCard.Width - 32), Math.Max(60, _reportCard.Height - 32));
    }
}
