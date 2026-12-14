using System.Diagnostics;

sealed class MainForm : Form
{
    private const string AnyFile = "Toate fișierele|*.*";
    private const string PdcFile = "Arhive PDC (*.pdc)|*.pdc";
    private readonly TabControl tabs = new() { Dock = DockStyle.Fill };
    private readonly ToolStripStatusLabel status = new("Gata.");
    private bool busy;

    public MainForm()
    {
        Text = "DataCompression – Compresia paralelă a datelor";
        Font = new Font("Segoe UI", 10);
        AutoScaleMode = AutoScaleMode.Font;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(820, 565);
        MinimumSize = new Size(680, 555);

        var statusStrip = new StatusStrip();
        statusStrip.Items.Add(status);
        Controls.Add(tabs);
        Controls.Add(statusStrip);
        BuildCompressionTab();
        BuildDecompressionTab();
        BuildBenchmarkTab();

        FormClosing += (_, args) =>
        {
            if (busy)
                args.Cancel = true;
        };
    }

    private void BuildCompressionTab()
    {
        var layout = AddTab("Compresie");
        var destination = new TextBox();
        var source = AddPath(layout, "Fișier sursă", "Alege…", () => OpenPath(AnyFile), path =>
        {
            if (string.IsNullOrWhiteSpace(destination.Text))
                destination.Text = path + ".pdc";
        });
        AddPath(layout, "Arhivă .pdc", "Salvează ca…",
            () => SavePath(PdcFile, "pdc", destination.Text), field: destination);

        var mode = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 148, AccessibleName = "Mod" };
        mode.Items.AddRange(["Secvențial", "Paralel"]);
        var threads = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 75, AccessibleName = "Thread-uri" };
        threads.Items.AddRange(Benchmark.ThreadCounts.Cast<object>().ToArray());
        mode.SelectedIndexChanged += (_, _) =>
        {
            bool parallel = mode.SelectedIndex == 1;
            threads.Enabled = parallel;
            threads.SelectedItem = parallel ? 4 : 1;
        };
        threads.SelectedIndexChanged += (_, _) =>
        {
            if (threads.SelectedItem is 1)
                mode.SelectedIndex = 0;
        };
        mode.SelectedIndex = 0;
        var settings = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = false };
        settings.Controls.AddRange([mode, new Label { Text = "Thread-uri", AutoSize = true, Margin = new Padding(14, 8, 4, 0) }, threads]);
        AddRow(layout, "Mod de compresie", settings);
        var action = new Button { Text = "Comprimă", AutoSize = true };
        AddRow(layout, "", action);
        var result = AddResult(layout, 125);

        action.Click += async (_, _) =>
        {
            result.Clear();
            await RunWork("Se comprimă fișierul…", async () =>
            {
                string input = SourcePath(source.Text);
                string archive = DestinationPath(destination.Text, ".pdc");
                int count = (int)threads.SelectedItem!;
                var data = await Task.Run(() => PdcArchive.Compress(input, archive, count));
                string reduction = data.Reduction is double value ? $"{value:F2}%" : "nedefinită pentru un fișier gol";
                result.Text = $"Compresie finalizată.{Environment.NewLine}" +
                    $"Timp de compresie: {data.Milliseconds:F2} ms{Environment.NewLine}" +
                    $"Dimensiune originală: {data.OriginalBytes:N0} octeți{Environment.NewLine}" +
                    $"Dimensiune comprimată: {data.ArchiveBytes:N0} octeți{Environment.NewLine}" +
                    $"Reducere: {reduction}";
                status.Text = "Arhiva a fost salvată.";
            });
        };
    }

    private void BuildDecompressionTab()
    {
        var layout = AddTab("Decompresie");
        var destination = new TextBox();
        var source = AddPath(layout, "Arhivă .pdc", "Alege…", () => OpenPath(PdcFile), path =>
        {
            if (string.IsNullOrWhiteSpace(destination.Text))
            {
                string name = Path.GetFileNameWithoutExtension(path);
                string restored = Path.GetFileNameWithoutExtension(name) + "-restaurat" + Path.GetExtension(name);
                destination.Text = Path.Combine(Path.GetDirectoryName(path)!, restored);
            }
        });
        AddPath(layout, "Fișier restaurat", "Salvează ca…",
            () => SavePath(AnyFile, "", destination.Text), field: destination);
        var action = new Button { Text = "Decomprimă", AutoSize = true };
        AddRow(layout, "", action);
        var result = AddResult(layout, 110);

        action.Click += async (_, _) =>
        {
            result.Clear();
            await RunWork("Se decomprimă și se verifică fișierul…", async () =>
            {
                string archive = SourcePath(source.Text);
                string output = DestinationPath(destination.Text);
                var data = await Task.Run(() =>
                {
                    var timer = Stopwatch.StartNew();
                    string hash = PdcArchive.Decompress(archive, output);
                    return (Hash: hash, Time: timer.Elapsed.TotalMilliseconds);
                });
                result.Text = $"Decompresie finalizată.{Environment.NewLine}" +
                    $"Timp de decompresie: {data.Time:F2} ms{Environment.NewLine}" +
                    $"Integritate SHA-256 verificată.{Environment.NewLine}{data.Hash}";
                status.Text = "Fișierul restaurat a fost salvat.";
            });
        };
    }

    private void BuildBenchmarkTab()
    {
        var layout = AddTab("Benchmark");
        var source = AddPath(layout, "Fișier de test", "Alege…", () => OpenPath(AnyFile));
        var actions = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = false };
        var run = new Button { Text = "Rulează benchmark", AutoSize = true };
        var export = new Button { Text = "Exportă CSV", AutoSize = true, Enabled = false };
        actions.Controls.AddRange([run, export]);
        AddRow(layout, "", actions);

        var table = new ListView
        {
            View = View.Details, FullRowSelect = true, HeaderStyle = ColumnHeaderStyle.Nonclickable,
            Dock = DockStyle.Top, Height = 150, AccessibleName = "Rezultatele benchmark-ului"
        };
        table.Columns.Add("Thread-uri", 110);
        table.Columns.Add("Mediană (ms)", 140);
        table.Columns.Add("Accelerare", 120);
        AddRow(layout, "Rezultate", table);
        var chart = new Panel { Dock = DockStyle.Top, Height = 142, BackColor = Color.White };
        AddRow(layout, "Timpi mediani", chart);
        Benchmark.Report? report = null;
        chart.Paint += (_, args) =>
        {
            if (report is null)
                return;

            double max = report.Summaries.Max(row => row.Median);
            int widest = Math.Max(1, chart.ClientSize.Width - 160);
            using var brush = new SolidBrush(Color.FromArgb(36, 100, 166));
            int y = 8;
            foreach (var row in report.Summaries)
            {
                int width = Math.Max(1, (int)(widest * row.Median / max));
                TextRenderer.DrawText(args.Graphics, $"{row.Threads}", Font, new Point(8, y), ForeColor);
                args.Graphics.FillRectangle(brush, 34, y + 2, width, 15);
                TextRenderer.DrawText(args.Graphics, $"{row.Median:F2} ms", Font, new Point(42 + width, y), ForeColor);
                y += 25;
            }
        };
        chart.Resize += (_, _) => chart.Invalidate();
        source.TextChanged += (_, _) =>
        {
            report = null;
            table.Items.Clear();
            chart.Invalidate();
            export.Enabled = false;
        };

        run.Click += async (_, _) =>
        {
            await RunWork("Se pregătește benchmark-ul…", async () =>
            {
                string input = SourcePath(source.Text);
                var progress = new Progress<string>(message =>
                {
                    if (busy)
                        status.Text = message;
                });
                var measured = await Task.Run(() => Benchmark.Run(input, progress));
                report = measured;
                table.Items.Clear();
                foreach (var row in measured.Summaries)
                    table.Items.Add(new ListViewItem([$"{row.Threads}", $"{row.Median:F2}", $"{row.Speedup:F2}×"]));
                chart.Invalidate();
                export.Enabled = true;
                status.Text = "Benchmark finalizat · 25 de măsurători.";
            });
        };

        export.Click += async (_, _) =>
        {
            if (report is not { } measured)
                return;
            string? path = SavePath("Fișiere CSV (*.csv)|*.csv", "csv", "benchmark.csv");
            if (path is null)
                return;
            await RunWork("Se exportă măsurătorile…", async () =>
            {
                string csv = DestinationPath(path, ".csv");
                await Task.Run(() => Benchmark.ExportCsv(measured, csv));
                status.Text = "Rezultatele CSV au fost salvate.";
            });
        };
    }

    private async Task RunWork(string message, Func<Task> work)
    {
        busy = true;
        tabs.Enabled = false;
        UseWaitCursor = true;
        status.Text = message;
        try
        {
            await work();
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException
            or ArgumentException or NotSupportedException or AggregateException)
        {
            status.Text = "Operația a eșuat.";
            string detail = error.GetBaseException() switch
            {
                EndOfStreamException => "Arhiva este incompletă sau deteriorată.",
                UnauthorizedAccessException => "Acces refuzat. Verifică permisiunile pentru fișiere și directoare.",
                var cause => cause.Message
            };
            MessageBox.Show(this, detail, "Eroare", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            UseWaitCursor = false;
            tabs.Enabled = true;
            busy = false;
        }
    }

    private TableLayoutPanel AddTab(string title)
    {
        var page = new TabPage(title) { BackColor = SystemColors.Window };
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(18), ColumnCount = 3
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 155));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
        page.Controls.Add(layout);
        tabs.TabPages.Add(page);
        return layout;
    }

    private static int AddRow(TableLayoutPanel layout, string label, Control control, bool span = true)
    {
        int row = layout.RowCount++;
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(new Label { Text = label, AutoSize = true, Margin = new Padding(3, 8, 3, 0) }, 0, row);
        control.Margin = new Padding(3, 4, 3, 8);
        layout.Controls.Add(control, 1, row);
        if (span)
            layout.SetColumnSpan(control, 2);
        return row;
    }

    private static TextBox AddPath(TableLayoutPanel layout, string label, string button, Func<string?> choose,
        Action<string>? onChosen = null, TextBox? field = null)
    {
        var path = field ?? new TextBox();
        path.AccessibleName = label;
        path.Dock = DockStyle.Top;
        int row = AddRow(layout, label, path, span: false);
        var browse = new Button { Text = button, Dock = DockStyle.Top, AutoSize = true };
        layout.Controls.Add(browse, 2, row);
        browse.Click += (_, _) =>
        {
            if (choose() is string selected)
            {
                path.Text = selected;
                onChosen?.Invoke(selected);
            }
        };
        return path;
    }

    private static TextBox AddResult(TableLayoutPanel layout, int height)
    {
        var box = new TextBox
        {
            Multiline = true, ReadOnly = true, Dock = DockStyle.Top, Height = height,
            BackColor = SystemColors.Window, ScrollBars = ScrollBars.Vertical, AccessibleName = "Rezultat"
        };
        AddRow(layout, "Rezultat", box);
        return box;
    }

    private string? OpenPath(string filter)
    {
        using var dialog = new OpenFileDialog { Filter = filter, Title = "Alege fișierul", RestoreDirectory = true };
        return dialog.ShowDialog(this) == DialogResult.OK ? dialog.FileName : null;
    }

    private string? SavePath(string filter, string extension, string suggested)
    {
        using var dialog = new SaveFileDialog
        {
            Filter = filter, DefaultExt = extension, FileName = suggested, OverwritePrompt = false,
            Title = "Alege destinația", RestoreDirectory = true
        };
        return dialog.ShowDialog(this) == DialogResult.OK ? dialog.FileName : null;
    }

    private static string SourcePath(string text)
    {
        string path = text.Trim().Trim('"');
        if (!File.Exists(path))
            throw new ArgumentException("Alege un fișier sursă existent.");
        return Path.GetFullPath(path);
    }

    private static string DestinationPath(string text, string? extension = null)
    {
        string path = text.Trim().Trim('"');
        if (path.Length == 0)
            throw new ArgumentException("Alege unde vrei să salvezi fișierul.");
        path = Path.GetFullPath(path);
        if (extension is not null && !extension.Equals(Path.GetExtension(path), StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException($"Fișierul de ieșire trebuie să aibă extensia {extension}.");
        if (File.Exists(path) || Directory.Exists(path))
            throw new ArgumentException("Destinația există deja. Alege un nume nou.");
        if (!Directory.Exists(Path.GetDirectoryName(path)))
            throw new ArgumentException("Alege un director de destinație existent.");
        return path;
    }
}
