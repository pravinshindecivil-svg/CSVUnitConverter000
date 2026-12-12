namespace CSVUnitConverter;

public sealed class MainForm : Form
{
    private readonly RadioButton rbFpsToMetric = new() { Text = "FPS to Metric", Checked = true, AutoSize = true };
    private readonly RadioButton rbMetricToFps = new() { Text = "Metric to FPS", AutoSize = true };
    private readonly RadioButton rbReplace = new() { Text = "Replace Text", AutoSize = true };

    private readonly CheckBox chkPrecision = new() { Text = "Apply Precision, n", AutoSize = true };
    private readonly NumericUpDown nudPrecision = new() { Minimum = 0, Maximum = 10, Value = 2, Width = 60 };
    private readonly Label lblPrecisionHelp = new()
    {
        Text = "n is the number of decimal places for the metric conversion and (1/2)^n for the inch conversion.",
        AutoSize = true, MaximumSize = new Size(520, 0)
    };

    private readonly TextBox txtSearch = new() { Width = 160 };
    private readonly TextBox txtOld = new() { Width = 160 };
    private readonly TextBox txtNew = new() { Width = 160 };

    private readonly TextBox txtSource = new() { Dock = DockStyle.Fill };
    private readonly TextBox txtDest = new() { Dock = DockStyle.Fill };
    private readonly Button btnSource = new() { Text = "...", Width = 40 };
    private readonly Button btnDest = new() { Text = "...", Width = 40 };

    private readonly ProgressBar progress = new() { Dock = DockStyle.Fill };
    private readonly Label lblStatus = new() { AutoSize = true, Text = "Ready." };
    private readonly Button btnConvert = new() { Text = "Convert", Width = 90 };
    private readonly Button btnClose = new() { Text = "Close", Width = 90 };

    private readonly Panel unitPanel = new() { AutoSize = true };
    private readonly Panel replacePanel = new() { AutoSize = true };

    private CancellationTokenSource? _cts;

    public MainForm()
    {
        Text = "CSV Unit Converter";
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(600, 430);
        Padding = new Padding(12);

        var root = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown,
            WrapContents = false, AutoScroll = false
        };
        Controls.Add(root);

        // Conversion type
        var gbType = new GroupBox { Text = "Conversion Type", Width = 570, Height = 190 };
        rbFpsToMetric.Location = new Point(12, 24);
        rbMetricToFps.Location = new Point(150, 24);
        rbReplace.Location = new Point(290, 24);

        chkPrecision.Location = new Point(0, 0);
        nudPrecision.Location = new Point(150, -3);
        lblPrecisionHelp.Location = new Point(0, 28);
        unitPanel.Location = new Point(12, 56);
        unitPanel.Controls.AddRange(new Control[] { chkPrecision, nudPrecision, lblPrecisionHelp });

        replacePanel.Location = new Point(12, 56);
        var l1 = new Label { Text = "In line containing", AutoSize = true, Location = new Point(0, 6) };
        txtSearch.Location = new Point(120, 2);
        var l2 = new Label { Text = "(blank = every line)", AutoSize = true, Location = new Point(290, 6) };
        var l3 = new Label { Text = "Replace", AutoSize = true, Location = new Point(0, 40) };
        txtOld.Location = new Point(120, 36);
        var l4 = new Label { Text = "by", AutoSize = true, Location = new Point(290, 40) };
        txtNew.Location = new Point(320, 36);
        txtNew.Width = 160;
        replacePanel.Controls.AddRange(new Control[] { l1, txtSearch, l2, l3, txtOld, l4, txtNew });

        gbType.Controls.AddRange(new Control[] { rbFpsToMetric, rbMetricToFps, rbReplace, unitPanel, replacePanel });
        root.Controls.Add(gbType);

        // Folders
        var gbFolders = new GroupBox { Text = "Folder Info", Width = 570, Height = 110 };
        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 2, Padding = new Padding(8, 4, 8, 4)
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 50));
        grid.Controls.Add(new Label { Text = "Source Folder", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
        grid.Controls.Add(txtSource, 1, 0);
        grid.Controls.Add(btnSource, 2, 0);
        grid.Controls.Add(new Label { Text = "Destination Folder", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 1);
        grid.Controls.Add(txtDest, 1, 1);
        grid.Controls.Add(btnDest, 2, 1);
        gbFolders.Controls.Add(grid);
        root.Controls.Add(gbFolders);

        progress.Width = 570; progress.Height = 22;
        root.Controls.Add(progress);
        root.Controls.Add(lblStatus);

        var buttons = new FlowLayoutPanel { Width = 570, Height = 40, FlowDirection = FlowDirection.RightToLeft };
        buttons.Controls.Add(btnClose);
        buttons.Controls.Add(btnConvert);
        root.Controls.Add(buttons);

        AcceptButton = btnConvert;

        // Events
        rbFpsToMetric.CheckedChanged += (_, _) => UpdateModeUi();
        rbMetricToFps.CheckedChanged += (_, _) => UpdateModeUi();
        rbReplace.CheckedChanged += (_, _) => UpdateModeUi();
        btnSource.Click += (_, _) => Browse(txtSource, syncDest: true);
        btnDest.Click += (_, _) => Browse(txtDest, syncDest: false);
        btnClose.Click += (_, _) => Close();
        btnConvert.Click += async (_, _) => await OnConvertAsync();
        FormClosing += (_, _) => _cts?.Cancel();

        UpdateModeUi();
    }

    private void UpdateModeUi()
    {
        bool replace = rbReplace.Checked;
        replacePanel.Visible = replace;
        unitPanel.Visible = !replace;
        // Rounding to (1/2)^n inch only makes sense when producing inches.
        chkPrecision.Enabled = rbMetricToFps.Checked;
        if (!rbMetricToFps.Checked) chkPrecision.Checked = false;
    }

    private void Browse(TextBox target, bool syncDest)
    {
        using var dlg = new FolderBrowserDialog { SelectedPath = target.Text };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        target.Text = dlg.SelectedPath;
        if (syncDest && string.IsNullOrWhiteSpace(txtDest.Text))
            txtDest.Text = dlg.SelectedPath;
    }

    private async Task OnConvertAsync()
    {
        if (_cts != null) { _cts.Cancel(); return; }      // button doubles as Cancel while running

        var src = txtSource.Text.Trim();
        var dst = txtDest.Text.Trim();
        if (!Directory.Exists(src) || !Directory.Exists(dst))
        {
            MessageBox.Show(this, "Enter valid folder name(s)....", Text,
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (string.Equals(Path.GetFullPath(src).TrimEnd('\\'), Path.GetFullPath(dst).TrimEnd('\\'),
                StringComparison.OrdinalIgnoreCase))
        {
            var r = MessageBox.Show(this,
                "Source and destination are the same folder. The original files will be overwritten.\n\nContinue?",
                Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
            if (r != DialogResult.Yes) return;
        }

        var mode = rbFpsToMetric.Checked ? ConversionMode.FpsToMetric
                 : rbMetricToFps.Checked ? ConversionMode.MetricToFps
                 : ConversionMode.ReplaceText;
        var opts = new ConversionOptions(mode, (int)nudPrecision.Value, chkPrecision.Checked,
            txtSearch.Text, txtOld.Text, txtNew.Text);

        _cts = new CancellationTokenSource();
        btnConvert.Text = "Cancel";
        var prog = new Progress<(int done, int total, string file)>(p =>
        {
            progress.Maximum = Math.Max(1, p.total);
            progress.Value = Math.Min(p.done, progress.Maximum);
            lblStatus.Text = p.file.Length > 0
                ? $"Processing {p.file}     (File No.: {p.done + 1} of {p.total})"
                : $"Processed {p.done} files.";
        });

        try
        {
            int n = await Task.Run(() => Converter.ConvertFolderAsync(src, dst, opts, prog, _cts.Token));
            lblStatus.Text = $"Processed {n} files.";
        }
        catch (OperationCanceledException) { lblStatus.Text = "Cancelled."; }
        catch (Exception ex)
        {
            lblStatus.Text = "Error.";
            MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _cts?.Dispose(); _cts = null;
            btnConvert.Text = "Convert";
        }
    }
}
