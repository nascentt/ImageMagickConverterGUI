using System.Diagnostics;
using System.Drawing;
using System.Text.Json;

namespace ImageMagickGui;

internal sealed class MainForm : Form
{
    private static readonly string[] Formats = ["PNG", "JPG", "WEBP", "AVIF", "GIF", "TIFF", "BMP", "ICO", "HEIC", "PDF"];
    private static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    { ".avif", ".bmp", ".dib", ".eps", ".gif", ".heic", ".heif", ".ico", ".jfif", ".jpe", ".jpeg", ".jpg", ".jp2", ".j2k", ".jxl", ".pbm", ".pgm", ".png", ".pnm", ".ppm", ".psd", ".svg", ".tga", ".tif", ".tiff", ".webp" };
    private readonly DataGridView grid = new();
    private readonly ComboBox formatBox = new();
    private readonly NumericUpDown qualityBox = new();
    private readonly TextBox outputBox = new();
    private readonly Label engineStatusLabel = new();
    private string? bundledMagickPath;
    private readonly CheckBox recursiveBox = new();
    private readonly CheckBox combineCheck = new();
    private readonly ToolTip toolTip = new();
    private readonly Button convertButton = new();
    private readonly Label statusLabel = new();
    private readonly Label countLabel = new();
    private readonly ProgressBar progress = new();
    private readonly List<QueueItem> items = [];
    private string? configPath;
    private bool isConverting;
    private int dragSourceRow = -1;
    private Point dragStartPoint;
    private bool updatingFormatOptions;

    private const string Ink = "#172033";
    private const string Muted = "#68758A";
    private const string Accent = "#4F46E5";
    private const string Border = "#E3E8F0";
    private const string Surface = "#FFFFFF";

    public MainForm()
    {
        Text = "ImageMagick Converter GUI";
        try
        {
            var appExe = Path.Combine(AppContext.BaseDirectory, "ImageMagick Converter GUI.exe");
            if (File.Exists(appExe)) Icon = System.Drawing.Icon.ExtractAssociatedIcon(appExe);
        }
        catch { }
        MinimumSize = new Size(820, 620);
        Size = new Size(1060, 740);
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = ColorTranslator.FromHtml("#F4F6FA");
        Font = new Font("Segoe UI", 9.5F);
        AllowDrop = true;
        DragEnter += OnDragEnter;
        DragDrop += OnDragDrop;

        configPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ImageMagickGui", "settings-v2.json");
        bundledMagickPath = Path.Combine(AppContext.BaseDirectory, "ImageMagick", "magick.exe");
        BuildUi();
        RefreshQueue();
        _ = CheckMagickAsync();
    }

    private void BuildUi()
    {
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(20, 14, 20, 14), BackColor = BackColor };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 82));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 82));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 174));
        Controls.Add(root);

        var header = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0) };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var titleStack = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0) };
        titleStack.Controls.Add(new Label { Text = "ImageMagick Converter GUI", AutoSize = true, Font = new Font("Segoe UI", 22, FontStyle.Bold), ForeColor = ColorTranslator.FromHtml(Ink), Margin = new Padding(0, 0, 0, 2) });
        titleStack.Controls.Add(new Label { Text = "Fast, simple batch image conversion on your PC", AutoSize = true, Font = new Font("Segoe UI", 10), ForeColor = ColorTranslator.FromHtml(Muted), Margin = new Padding(2, 0, 0, 0) });
        header.Controls.Add(titleStack, 0, 0);
        var headerActions = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Anchor = AnchorStyles.Right, Margin = new Padding(0, 22, 0, 0) };
        engineStatusLabel.Text = "Checking engine…";
        engineStatusLabel.AutoSize = true;
        engineStatusLabel.ForeColor = ColorTranslator.FromHtml(Muted);
        engineStatusLabel.Margin = new Padding(0, 8, 12, 0);
        headerActions.Controls.Add(engineStatusLabel);
        var settingsButton = MakeButton("⚙  Settings", false);
        settingsButton.Height = 36;
        settingsButton.Click += (_, _) => OpenSettings();
        headerActions.Controls.Add(settingsButton);
        header.Controls.Add(headerActions, 1, 0);
        root.Controls.Add(header, 0, 0);

        var settingsCard = Card();
        var settings = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 8, RowCount = 1, Padding = new Padding(15, 12, 15, 12) };
        settings.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        settings.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
        settings.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 18));
        settings.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        settings.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 82));
        settings.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        settings.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        settings.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        settings.Controls.Add(FieldLabel("Convert to"), 0, 0);
        formatBox.DropDownStyle = ComboBoxStyle.DropDownList;
        formatBox.Items.AddRange(Formats.Cast<object>().ToArray());
        formatBox.SelectedIndex = 0;
        StyleCombo(formatBox);
        settings.Controls.Add(formatBox, 1, 0);
        settings.Controls.Add(FieldLabel("Quality"), 3, 0);
        qualityBox.Minimum = 1; qualityBox.Maximum = 100; qualityBox.Value = 90; qualityBox.Width = 72;
        qualityBox.Font = Font;
        qualityBox.Margin = new Padding(0, 4, 4, 0);
        settings.Controls.Add(qualityBox, 4, 0);
        var qualityNote = new Label { Text = "(for lossy formats)", AutoSize = true, ForeColor = ColorTranslator.FromHtml(Muted), Anchor = AnchorStyles.Left, Margin = new Padding(0, 8, 0, 0) };
        settings.Controls.Add(qualityNote, 5, 0);
        combineCheck.Text = "Combine to one file";
        combineCheck.AutoSize = true;
        combineCheck.ForeColor = ColorTranslator.FromHtml(Muted);
        combineCheck.Anchor = AnchorStyles.Right;
        combineCheck.Margin = new Padding(0, 7, 14, 0);
        settings.Controls.Add(combineCheck, 6, 0);
        toolTip.SetToolTip(combineCheck, "GIF, WebP, and AVIF become animations; PDF and TIFF become multi-page files; ICO stores multiple icon images.");
        recursiveBox.Text = "Include subfolders";
        recursiveBox.AutoSize = true;
        recursiveBox.ForeColor = ColorTranslator.FromHtml(Muted);
        recursiveBox.Anchor = AnchorStyles.Right;
        recursiveBox.Margin = new Padding(0, 7, 0, 0);
        settings.Controls.Add(recursiveBox, 7, 0);
        settingsCard.Controls.Add(settings);
        root.Controls.Add(settingsCard, 0, 1);

        var queueCard = Card();
        var queueLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Padding = new Padding(16, 12, 16, 12) };
        queueLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 45));
        queueLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var queueHeader = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        queueHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        queueHeader.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var queueTitle = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = new Padding(0), Padding = new Padding(0, 5, 0, 0) };
        queueTitle.Controls.Add(new Label { Text = "Files to convert", AutoSize = true, Font = new Font(Font, FontStyle.Bold), ForeColor = ColorTranslator.FromHtml(Ink) });
        countLabel.Text = "0 files"; countLabel.AutoSize = true; countLabel.ForeColor = ColorTranslator.FromHtml(Muted); countLabel.Margin = new Padding(9, 2, 0, 0);
        queueTitle.Controls.Add(countLabel);
        queueHeader.Controls.Add(queueTitle, 0, 0);
        var actions = new FlowLayoutPanel { AutoSize = true, WrapContents = false, FlowDirection = FlowDirection.LeftToRight, Margin = new Padding(0) };
        var addFiles = MakeButton("＋  Add files", false); addFiles.Click += (_, _) => AddFiles();
        var addFolder = MakeButton("Add folder", false); addFolder.Click += (_, _) => AddFolder();
        var remove = MakeButton("Remove", false); remove.Click += (_, _) => RemoveSelected();
        var clear = MakeButton("Clear", false); clear.Click += (_, _) => { if (!isConverting) { items.Clear(); RefreshQueue(); } };
        actions.Controls.AddRange([addFiles, addFolder, remove, clear]);
        queueHeader.Controls.Add(actions, 1, 0);
        queueLayout.Controls.Add(queueHeader, 0, 0);

        grid.Dock = DockStyle.Fill;
        grid.AllowUserToAddRows = false; grid.AllowUserToDeleteRows = false; grid.AllowUserToResizeRows = false;
        grid.ReadOnly = true; grid.MultiSelect = true; grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.AllowDrop = true;
        grid.RowHeadersVisible = false; grid.BackgroundColor = Color.White; grid.BorderStyle = BorderStyle.None;
        grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        grid.GridColor = ColorTranslator.FromHtml("#EEF1F5");
        grid.EnableHeadersVisualStyles = false;
        grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle { BackColor = ColorTranslator.FromHtml("#F8FAFC"), ForeColor = ColorTranslator.FromHtml(Muted), Font = new Font(Font, FontStyle.Bold), Padding = new Padding(8, 5, 5, 5), SelectionBackColor = ColorTranslator.FromHtml("#F8FAFC"), SelectionForeColor = ColorTranslator.FromHtml(Muted) };
        grid.DefaultCellStyle = new DataGridViewCellStyle { BackColor = Color.White, ForeColor = ColorTranslator.FromHtml(Ink), SelectionBackColor = ColorTranslator.FromHtml("#EEF2FF"), SelectionForeColor = ColorTranslator.FromHtml(Ink), Padding = new Padding(8, 4, 4, 4) };
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "name", HeaderText = "FILE", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, FillWeight = 48 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "folder", HeaderText = "LOCATION", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, FillWeight = 40 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "status", HeaderText = "STATUS", Width = 120 });
        toolTip.SetToolTip(grid, "Drag a row to change processing order, or right-click for Move up/down.");
        var moveUp = new ToolStripMenuItem("Move up");
        moveUp.Click += (_, _) => MoveSelectedRows(-1);
        var moveDown = new ToolStripMenuItem("Move down");
        moveDown.Click += (_, _) => MoveSelectedRows(1);
        var rowMenu = new ContextMenuStrip();
        rowMenu.Items.AddRange([moveUp, moveDown]);
        rowMenu.Opening += (_, e) =>
        {
            var selected = grid.SelectedRows.Cast<DataGridViewRow>().Select(r => r.Index).ToArray();
            moveUp.Enabled = !isConverting && selected.Length > 0 && selected.Min() > 0;
            moveDown.Enabled = !isConverting && selected.Length > 0 && selected.Max() < items.Count - 1;
            if (isConverting || selected.Length == 0) e.Cancel = true;
        };
        grid.ContextMenuStrip = rowMenu;
        grid.CellMouseDown += (_, e) =>
        {
            if (e.Button == MouseButtons.Right && e.RowIndex >= 0 && !grid.Rows[e.RowIndex].Selected)
            {
                grid.ClearSelection();
                grid.Rows[e.RowIndex].Selected = true;
                grid.CurrentCell = grid.Rows[e.RowIndex].Cells[Math.Max(0, e.ColumnIndex)];
            }
        };
        grid.MouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Left || isConverting) return;
            var hit = grid.HitTest(e.X, e.Y);
            dragSourceRow = hit.RowIndex;
            dragStartPoint = e.Location;
            if (dragSourceRow >= 0 && !grid.Rows[dragSourceRow].Selected)
            {
                grid.ClearSelection();
                grid.Rows[dragSourceRow].Selected = true;
            }
        };
        grid.MouseMove += (_, e) =>
        {
            if (isConverting || dragSourceRow < 0 || (e.Button & MouseButtons.Left) == 0) return;
            var dragSize = SystemInformation.DragSize;
            if (Math.Abs(e.X - dragStartPoint.X) < dragSize.Width / 2 && Math.Abs(e.Y - dragStartPoint.Y) < dragSize.Height / 2) return;
            var source = dragSourceRow;
            dragSourceRow = -1;
            grid.DoDragDrop(new DataObject("ImageMagickQueueRow", source), DragDropEffects.Move);
        };
        grid.DragEnter += (_, e) =>
        {
            if (isConverting) e.Effect = DragDropEffects.None;
            else if (e.Data?.GetDataPresent("ImageMagickQueueRow") == true) e.Effect = DragDropEffects.Move;
            else if (e.Data?.GetDataPresent(DataFormats.FileDrop) == true) e.Effect = DragDropEffects.Copy;
            else e.Effect = DragDropEffects.None;
        };
        grid.DragOver += (_, e) =>
        {
            if (isConverting) e.Effect = DragDropEffects.None;
            else if (e.Data?.GetDataPresent("ImageMagickQueueRow") == true) e.Effect = DragDropEffects.Move;
            else if (e.Data?.GetDataPresent(DataFormats.FileDrop) == true) e.Effect = DragDropEffects.Copy;
            else e.Effect = DragDropEffects.None;
        };
        grid.DragDrop += (_, e) =>
        {
            if (isConverting) return;
            if (e.Data?.GetData("ImageMagickQueueRow") is int source)
            {
                var client = grid.PointToClient(new Point(e.X, e.Y));
                var hit = grid.HitTest(client.X, client.Y);
                var insertion = hit.RowIndex < 0 ? items.Count : hit.RowIndex + (client.Y > grid.GetRowDisplayRectangle(hit.RowIndex, false).Top + grid.Rows[hit.RowIndex].Height / 2 ? 1 : 0);
                MoveQueueItem(source, insertion);
            }
            else if (e.Data?.GetData(DataFormats.FileDrop) is string[] paths) AddPaths(paths, false);
        };
        grid.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex < 0 || e.RowIndex >= items.Count) return;
            var item = items[e.RowIndex];
            if (item.Status == "Failed") MessageBox.Show(this, item.Error ?? "No error details available.", Path.GetFileName(item.InputPath), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            else if ((item.Status is "Done" or "Combined") && item.OutputPath is not null) OpenContainingFolder(item.OutputPath);
            else OpenContainingFolder(item.InputPath);
        };
        queueLayout.Controls.Add(grid, 0, 1);
        queueCard.Controls.Add(queueLayout);
        root.Controls.Add(queueCard, 0, 2);

        var footerCard = Card();
        var footer = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(16, 10, 16, 10) };
        footer.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        footer.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        footer.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var outputRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1 };
        outputRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); outputRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); outputRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        outputRow.Controls.Add(FieldLabel("Save to"), 0, 0);
        StyleTextBox(outputBox); outputBox.PlaceholderText = "Choose an output folder"; outputBox.Dock = DockStyle.Fill; outputBox.Margin = new Padding(8, 0, 8, 0);
        outputRow.Controls.Add(outputBox, 1, 0);
        var browse = MakeButton("Browse…", false); browse.Click += (_, _) => ChooseOutputFolder();
        outputRow.Controls.Add(browse, 2, 0);
        footer.Controls.Add(outputRow, 0, 0);
        progress.Dock = DockStyle.Fill; progress.Style = ProgressBarStyle.Continuous; progress.Margin = new Padding(0, 8, 0, 3);
        footer.Controls.Add(progress, 0, 1);
        var bottom = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        statusLabel.Text = "Add images or drop them anywhere in this window."; statusLabel.AutoSize = false; statusLabel.AutoEllipsis = true; statusLabel.ForeColor = ColorTranslator.FromHtml(Muted); statusLabel.Dock = DockStyle.Fill; statusLabel.TextAlign = ContentAlignment.MiddleLeft; statusLabel.Margin = new Padding(0, 2, 8, 0);
        bottom.Controls.Add(statusLabel, 0, 0);
        convertButton.Text = "Convert images"; convertButton.Width = 180; convertButton.Height = 40; convertButton.Margin = new Padding(0, 1, 0, 0);
        convertButton.BackColor = ColorTranslator.FromHtml(Accent); convertButton.ForeColor = Color.White; convertButton.FlatStyle = FlatStyle.Flat; convertButton.FlatAppearance.BorderSize = 0;
        convertButton.Font = new Font(Font, FontStyle.Bold); convertButton.Cursor = Cursors.Hand;
        convertButton.Click += async (_, _) => await ConvertAsync();
        bottom.Controls.Add(convertButton, 1, 0);
        footer.Controls.Add(bottom, 0, 2);
        footerCard.Controls.Add(footer);
        root.Controls.Add(footerCard, 0, 3);

        formatBox.SelectedIndexChanged += (_, _) =>
        {
            if (updatingFormatOptions) return;
            UpdateQualityUi();
            UpdateCombineUi();
        };
        combineCheck.CheckedChanged += (_, _) => UpdateFormatOptions();
        UpdateQualityUi();
        UpdateCombineUi();
    }

    private static Panel Card() => new() { Dock = DockStyle.Fill, BackColor = Color.White, Margin = new Padding(0, 4, 0, 8), Padding = new Padding(0) };
    private static Label FieldLabel(string text) => new() { Text = text, AutoSize = true, ForeColor = ColorTranslator.FromHtml(Ink), Font = new Font("Segoe UI", 9.5F, FontStyle.Bold), Anchor = AnchorStyles.Left, Margin = new Padding(0, 7, 9, 0) };
    private static void StyleTextBox(TextBox box) { box.BorderStyle = BorderStyle.FixedSingle; box.Font = new Font("Segoe UI", 9.5F); box.Height = 31; box.Margin = new Padding(0, 2, 0, 0); }
    private static void StyleCombo(ComboBox box) { box.Font = new Font("Segoe UI", 9.5F); box.Width = 122; box.DropDownHeight = 300; box.Margin = new Padding(0, 2, 0, 0); }
    private static Button MakeButton(string text, bool primary)
    {
        var b = new Button { Text = text, AutoSize = true, Height = 32, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand, Font = new Font("Segoe UI", 9F, FontStyle.Bold), Margin = new Padding(0, 0, 6, 0), Padding = new Padding(7, 0, 7, 0) };
        b.FlatAppearance.BorderColor = ColorTranslator.FromHtml(Border);
        b.BackColor = primary ? ColorTranslator.FromHtml(Accent) : Color.White;
        b.ForeColor = primary ? Color.White : ColorTranslator.FromHtml(Ink);
        return b;
    }

    private void UpdateQualityUi() => qualityBox.Enabled = formatBox.SelectedItem?.ToString() is "JPG" or "WEBP" or "AVIF" or "HEIC";

    private void UpdateFormatOptions()
    {
        var selectedFormat = formatBox.SelectedItem?.ToString();
        var options = combineCheck.Checked ? Formats.Where(IsCombineFormat).ToArray() : Formats;
        if (!formatBox.Items.Cast<string>().SequenceEqual(options, StringComparer.OrdinalIgnoreCase))
        {
            updatingFormatOptions = true;
            formatBox.BeginUpdate();
            try
            {
                formatBox.Items.Clear();
                formatBox.Items.AddRange(options.Cast<object>().ToArray());
                formatBox.SelectedItem = selectedFormat is not null && options.Contains(selectedFormat, StringComparer.OrdinalIgnoreCase)
                    ? selectedFormat
                    : options[0];
            }
            finally
            {
                formatBox.EndUpdate();
                updatingFormatOptions = false;
            }
        }
        UpdateQualityUi();
        UpdateCombineUi();
    }

    private void UpdateCombineUi()
    {
        var format = formatBox.SelectedItem?.ToString() ?? string.Empty;
        combineCheck.Enabled = !isConverting;
        toolTip.SetToolTip(combineCheck, combineCheck.Checked
            ? $"Create one {CombinationDescription(format)}; queued order determines frame/page order."
            : "Check to filter the format list to GIF/WebP/AVIF animations, multi-page PDF/TIFF, and multi-image ICO. You can enable this before adding files.");
    }

    private static string CombinationDescription(string format) => format switch
    {
        "GIF" => "animated GIF",
        "WEBP" => "animated WebP",
        "AVIF" => "animated AVIF",
        "PDF" => "multi-page PDF",
        "TIFF" => "multi-page TIFF",
        "ICO" => "multi-image icon",
        _ => $"combined {format}"
    };

    private void OnDragEnter(object? sender, DragEventArgs e) => e.Effect = !isConverting && e.Data?.GetDataPresent(DataFormats.FileDrop) == true ? DragDropEffects.Copy : DragDropEffects.None;
    private void OnDragDrop(object? sender, DragEventArgs e) { if (e.Data?.GetData(DataFormats.FileDrop) is string[] paths) AddPaths(paths, false); }

    private void AddFiles()
    {
        if (isConverting) return;
        using var dialog = new OpenFileDialog { Title = "Choose images", Filter = "Image files|*.avif;*.bmp;*.dib;*.eps;*.gif;*.heic;*.heif;*.ico;*.jfif;*.jpe;*.jpeg;*.jpg;*.jp2;*.j2k;*.jxl;*.pbm;*.pgm;*.png;*.pnm;*.ppm;*.psd;*.svg;*.tga;*.tif;*.tiff;*.webp|All files|*.*", Multiselect = true, CheckFileExists = true };
        if (dialog.ShowDialog(this) == DialogResult.OK) AddPaths(dialog.FileNames, false);
    }

    private void AddFolder()
    {
        if (isConverting) return;
        using var dialog = new FolderBrowserDialog { Description = "Choose a folder containing images", UseDescriptionForTitle = true, ShowNewFolderButton = false };
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            try
            {
                var option = recursiveBox.Checked ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
                AddPaths(Directory.EnumerateFiles(dialog.SelectedPath, "*", option).Where(f => ImageExtensions.Contains(Path.GetExtension(f))).ToArray(), true);
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Could not read folder", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }
    }

    private void AddPaths(IEnumerable<string> paths, bool fromFolder)
    {
        var known = new HashSet<string>(items.Select(i => i.InputPath), StringComparer.OrdinalIgnoreCase);
        int added = 0;
        foreach (var raw in paths)
        {
            try
            {
                var path = Path.GetFullPath(raw);
                if (!File.Exists(path) || (!fromFolder && !ImageExtensions.Contains(Path.GetExtension(path))) || !known.Add(path)) continue;
                items.Add(new QueueItem(path)); added++;
            }
            catch { }
        }
        RefreshQueue();
        if (added > 0)
        {
            if (string.IsNullOrWhiteSpace(outputBox.Text)) outputBox.Text = Path.Combine(Path.GetDirectoryName(items[^added].InputPath)!, "Converted");
            statusLabel.Text = $"Added {added} image{(added == 1 ? "" : "s")}. Double-click a row to open its location.";
        }
        else if (paths.Any()) statusLabel.Text = "No new supported image files were added.";
    }

    private void RemoveSelected()
    {
        if (isConverting) return;
        var selected = grid.SelectedRows.Cast<DataGridViewRow>().Select(r => r.Index).OrderByDescending(i => i).ToArray();
        foreach (var i in selected) if (i >= 0 && i < items.Count) items.RemoveAt(i);
        RefreshQueue();
    }

    private void MoveSelectedRows(int direction)
    {
        if (isConverting) return;
        var selectedItems = grid.SelectedRows.Cast<DataGridViewRow>()
            .Select(r => r.Tag as QueueItem)
            .Where(i => i is not null)
            .Cast<QueueItem>()
            .ToHashSet();
        if (selectedItems.Count == 0) return;

        if (direction < 0)
        {
            for (int i = 1; i < items.Count; i++)
                if (selectedItems.Contains(items[i]) && !selectedItems.Contains(items[i - 1]))
                    (items[i - 1], items[i]) = (items[i], items[i - 1]);
        }
        else
        {
            for (int i = items.Count - 2; i >= 0; i--)
                if (selectedItems.Contains(items[i]) && !selectedItems.Contains(items[i + 1]))
                    (items[i], items[i + 1]) = (items[i + 1], items[i]);
        }

        RefreshQueue();
        foreach (DataGridViewRow row in grid.Rows)
            row.Selected = row.Tag is QueueItem item && selectedItems.Contains(item);
        var firstSelected = grid.Rows.Cast<DataGridViewRow>().FirstOrDefault(r => r.Selected);
        if (firstSelected is not null) grid.CurrentCell = firstSelected.Cells[0];
    }

    private void MoveQueueItem(int sourceIndex, int insertionIndex)
    {
        if (isConverting || sourceIndex < 0 || sourceIndex >= items.Count) return;
        insertionIndex = Math.Clamp(insertionIndex, 0, items.Count);
        var item = items[sourceIndex];
        items.RemoveAt(sourceIndex);
        if (insertionIndex > sourceIndex) insertionIndex--;
        insertionIndex = Math.Clamp(insertionIndex, 0, items.Count);
        if (insertionIndex == sourceIndex)
        {
            items.Insert(sourceIndex, item);
            return;
        }
        items.Insert(insertionIndex, item);
        RefreshQueue();
        grid.ClearSelection();
        if (insertionIndex < grid.Rows.Count)
        {
            grid.Rows[insertionIndex].Selected = true;
            grid.CurrentCell = grid.Rows[insertionIndex].Cells[0];
        }
    }

    private void RefreshQueue()
    {
        grid.Rows.Clear();
        foreach (var item in items)
        {
            var index = grid.Rows.Add(Path.GetFileName(item.InputPath), Path.GetDirectoryName(item.InputPath) ?? string.Empty, item.Status);
            grid.Rows[index].Tag = item;
            if (item.Status is "Done" or "Combined") grid.Rows[index].Cells[2].Style.ForeColor = ColorTranslator.FromHtml("#16803C");
            else if (item.Status == "Failed") grid.Rows[index].Cells[2].Style.ForeColor = ColorTranslator.FromHtml("#C0392B");
            else if (item.Status == "Converting…") grid.Rows[index].Cells[2].Style.ForeColor = ColorTranslator.FromHtml(Accent);
        }
        countLabel.Text = $"{items.Count} file{(items.Count == 1 ? "" : "s")}";
        convertButton.Enabled = !isConverting && items.Count > 0 && !string.IsNullOrWhiteSpace(FindMagickPath());
        UpdateCombineUi();
    }

    private void ChooseOutputFolder()
    {
        using var dialog = new FolderBrowserDialog { Description = "Choose where converted images will be saved", UseDescriptionForTitle = true, ShowNewFolderButton = true };
        if (Directory.Exists(outputBox.Text)) dialog.SelectedPath = outputBox.Text;
        if (dialog.ShowDialog(this) == DialogResult.OK) outputBox.Text = dialog.SelectedPath;
    }

    private async Task ConvertAsync()
    {
        if (isConverting || items.Count == 0) return;
        var magick = FindMagickPath();
        if (magick is null) { OpenSettings(); return; }
        var outputDirectory = outputBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(outputDirectory))
        {
            outputDirectory = Path.Combine(Path.GetDirectoryName(items[0].InputPath)!, "Converted");
            outputBox.Text = outputDirectory;
        }
        try { Directory.CreateDirectory(outputDirectory); }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "Output folder unavailable", MessageBoxButtons.OK, MessageBoxIcon.Error); return; }

        isConverting = true;
        SetBusy(true);
        var pending = items.ToList();
        var format = formatBox.SelectedItem?.ToString() ?? "PNG";
        var combine = combineCheck.Checked && IsCombineFormat(format);
        progress.Minimum = 0; progress.Maximum = Math.Max(1, combine ? 1 : pending.Count); progress.Value = 0;
        int succeeded = 0, failed = 0;
        if (combine)
        {
            foreach (var item in pending) item.Status = "Combining…";
            statusLabel.Text = $"Combining {pending.Count} images into one {CombinationDescription(format)}…";
            RefreshQueue();
            var output = GetCombinedOutputPath(pending, outputDirectory, format);
            try
            {
                await RunMagickCombinedAsync(magick, pending.Select(i => i.InputPath).ToArray(), output, format);
                foreach (var item in pending) { item.Status = "Combined"; item.OutputPath = output; }
                succeeded = pending.Count;
                progress.Value = 1;
            }
            catch (Exception ex)
            {
                foreach (var item in pending) { item.Status = "Failed"; item.Error = ex.Message; }
                failed = pending.Count;
            }
            RefreshQueue();
        }
        else
        {
            foreach (var item in pending)
            {
                item.Status = "Converting…";
                RefreshQueue();
                var output = GetOutputPath(item.InputPath, outputDirectory, format);
                try
                {
                    await RunMagickAsync(magick, item.InputPath, output);
                    item.Status = "Done";
                    item.OutputPath = output;
                    succeeded++;
                }
                catch (Exception ex)
                {
                    item.Status = "Failed";
                    item.Error = ex.Message;
                    failed++;
                }
                progress.Value = Math.Min(progress.Maximum, progress.Value + 1);
                statusLabel.Text = failed == 0 ? $"Converted {succeeded} of {pending.Count}…" : $"{succeeded} converted · {failed} failed";
                RefreshQueue();
            }
        }
        isConverting = false;
        SetBusy(false);
        var outputSummary = combine ? $"Combined {pending.Count} images into one {CombinationDescription(format)}" : $"Converted {succeeded} image{(succeeded == 1 ? "" : "s")}";
        statusLabel.Text = failed == 0 ? $"Finished — {outputSummary}. Saved to {outputDirectory}" : $"Finished — {succeeded} converted, {failed} failed. Double-click failed rows for details.";
        var failedItems = items.Where(i => i.Status == "Failed").ToArray();
        if (failedItems.Length > 0)
        {
            var details = string.Join(Environment.NewLine + Environment.NewLine, failedItems.Take(5).Select(i => $"{Path.GetFileName(i.InputPath)}: {i.Error}"));
            MessageBox.Show(this, details, "Some images could not be converted", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        else
        {
            var answer = MessageBox.Show(this, $"Converted images are ready in:\n{outputDirectory}\n\nOpen the folder?", "Conversion complete", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
            if (answer == DialogResult.Yes) OpenContainingFolder(outputDirectory);
        }
    }

    private void SetBusy(bool busy)
    {
        convertButton.Text = busy ? "Converting…" : "Convert images";
        convertButton.Enabled = !busy && items.Count > 0 && FindMagickPath() is not null;
        UpdateCombineUi();
        UseWaitCursor = busy;
    }

    private string GetOutputPath(string input, string directory, string format)
    {
        var extension = format == "JPG" ? ".jpg" : "." + format.ToLowerInvariant();
        var stem = Path.GetFileNameWithoutExtension(input);
        var candidate = Path.Combine(directory, stem + extension);
        if (string.Equals(Path.GetFullPath(candidate), Path.GetFullPath(input), StringComparison.OrdinalIgnoreCase)) candidate = Path.Combine(directory, stem + "-converted" + extension);
        int n = 2;
        while (File.Exists(candidate)) candidate = Path.Combine(directory, $"{stem} ({n++}){extension}");
        return candidate;
    }

    private static bool IsCombineFormat(string format) => format is "GIF" or "WEBP" or "AVIF" or "TIFF" or "PDF" or "ICO";

    private string GetCombinedOutputPath(IReadOnlyList<QueueItem> inputs, string directory, string format)
    {
        var extension = format == "JPG" ? ".jpg" : "." + format.ToLowerInvariant();
        var stem = $"Combined ({inputs.Count} images)";
        var candidate = Path.Combine(directory, stem + extension);
        if (inputs.Any(i => string.Equals(Path.GetFullPath(candidate), Path.GetFullPath(i.InputPath), StringComparison.OrdinalIgnoreCase))) candidate = Path.Combine(directory, stem + "-combined" + extension);
        int n = 2;
        var baseStem = Path.GetFileNameWithoutExtension(candidate);
        while (File.Exists(candidate)) candidate = Path.Combine(directory, $"{baseStem} ({n++}){extension}");
        return candidate;
    }

    private async Task RunMagickCombinedAsync(string exe, IReadOnlyList<string> inputs, string output, string format)
    {
        var ext = Path.GetExtension(output).ToLowerInvariant();
        var start = CreateMagickStartInfo(exe);
        if (format == "GIF")
        {
            start.ArgumentList.Add("-delay"); start.ArgumentList.Add("10");
        }
        foreach (var input in inputs) start.ArgumentList.Add(input);
        if (format is "GIF" or "WEBP" or "AVIF")
        {
            start.ArgumentList.Add("-loop"); start.ArgumentList.Add("0");
        }
        if (ext is ".jpg" or ".webp" or ".avif")
        {
            if (ext == ".jpg")
            {
                start.ArgumentList.Add("-background"); start.ArgumentList.Add("white"); start.ArgumentList.Add("-alpha"); start.ArgumentList.Add("remove"); start.ArgumentList.Add("-alpha"); start.ArgumentList.Add("off");
            }
            start.ArgumentList.Add("-quality"); start.ArgumentList.Add(((int)qualityBox.Value).ToString());
        }
        start.ArgumentList.Add(output);
        using var process = new Process { StartInfo = start };
        process.Start();
        var stderrTask = process.StandardError.ReadToEndAsync();
        var stdoutTask = process.StandardOutput.ReadToEndAsync();
        await process.WaitForExitAsync();
        var stderr = await stderrTask;
        _ = await stdoutTask;
        if (process.ExitCode != 0) throw new InvalidOperationException(string.IsNullOrWhiteSpace(stderr) ? $"ImageMagick exited with code {process.ExitCode}." : stderr.Trim());
        if (!File.Exists(output) || new FileInfo(output).Length == 0) throw new InvalidOperationException(string.IsNullOrWhiteSpace(stderr) ? "ImageMagick did not create an output file. Check that the selected format supports writing." : stderr.Trim());
    }

    private async Task RunMagickAsync(string exe, string input, string output)
    {
        var ext = Path.GetExtension(output).ToLowerInvariant();
        var args = new List<string> { input };
        if (ext is ".jpg" or ".webp" or ".avif" or ".heic")
        {
            if (ext == ".jpg") args.AddRange(["-background", "white", "-alpha", "remove", "-alpha", "off"]);
            args.Add("-quality"); args.Add(((int)qualityBox.Value).ToString());
        }
        args.Add(output);
        var start = CreateMagickStartInfo(exe);
        foreach (var arg in args) start.ArgumentList.Add(arg);
        using var process = new Process { StartInfo = start };
        process.Start();
        var stderrTask = process.StandardError.ReadToEndAsync();
        var stdoutTask = process.StandardOutput.ReadToEndAsync();
        await process.WaitForExitAsync();
        var stderr = await stderrTask;
        _ = await stdoutTask;
        if (process.ExitCode != 0) throw new InvalidOperationException(string.IsNullOrWhiteSpace(stderr) ? $"ImageMagick exited with code {process.ExitCode}." : stderr.Trim());
        if (!File.Exists(output) || new FileInfo(output).Length == 0) throw new InvalidOperationException(string.IsNullOrWhiteSpace(stderr) ? "ImageMagick did not create an output file." : stderr.Trim());
    }

    private void OpenSettings()
    {
        using var dialog = new SettingsForm(ReadCustomMagickPath(), bundledMagickPath!);
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            SaveCustomMagickPath(dialog.CustomMagickPath);
            _ = CheckMagickAsync();
        }
    }

    private string? FindMagickPath()
    {
        var custom = ReadCustomMagickPath();
        if (!string.IsNullOrWhiteSpace(custom) && File.Exists(custom)) return custom;
        if (File.Exists(bundledMagickPath)) return bundledMagickPath;

        var pathDirs = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var dir in pathDirs)
        {
            var candidate = Path.Combine(dir.Trim('"'), "magick.exe");
            if (File.Exists(candidate)) return candidate;
        }
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        if (Directory.Exists(programFiles))
        {
            try
            {
                foreach (var folder in Directory.EnumerateDirectories(programFiles, "ImageMagick*", SearchOption.TopDirectoryOnly))
                {
                    var candidate = Path.Combine(folder, "magick.exe");
                    if (File.Exists(candidate)) return candidate;
                }
            }
            catch { }
        }
        return null;
    }

    private async Task CheckMagickAsync()
    {
        var path = FindMagickPath();
        if (path is null)
        {
            engineStatusLabel.Text = "Engine unavailable";
            engineStatusLabel.ForeColor = ColorTranslator.FromHtml("#C0392B");
            statusLabel.Text = "ImageMagick could not be found. Check Settings.";
            RefreshQueue();
            return;
        }

        var bundled = IsBundledEngine(path);
        engineStatusLabel.Text = bundled ? "Bundled engine" : "Custom engine";
        engineStatusLabel.ForeColor = ColorTranslator.FromHtml("#16803C");
        RefreshQueue();
        try
        {
            var start = CreateMagickStartInfo(path);
            start.ArgumentList.Add("-version");
            using var process = Process.Start(start);
            if (process is null) return;
            var stdoutTask = process.StandardOutput.ReadToEndAsync();
            var stderrTask = process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync();
            var text = await stdoutTask;
            _ = await stderrTask;
            var firstLine = text.Split('\n', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim();
            if (!string.IsNullOrEmpty(firstLine)) statusLabel.Text = firstLine + " · Add images or drop them here to begin.";
        }
        catch (Exception ex)
        {
            engineStatusLabel.Text = "Engine error";
            engineStatusLabel.ForeColor = ColorTranslator.FromHtml("#C0392B");
            statusLabel.Text = "Could not run ImageMagick: " + ex.Message;
        }
    }

    private ProcessStartInfo CreateMagickStartInfo(string exe)
    {
        var directory = Path.GetDirectoryName(exe) ?? AppContext.BaseDirectory;
        var start = new ProcessStartInfo { FileName = exe, WorkingDirectory = directory, UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true };
        if (IsBundledEngine(exe)) start.Environment["MAGICK_CONFIGURE_PATH"] = directory;
        return start;
    }

    private bool IsBundledEngine(string path) => !string.IsNullOrWhiteSpace(bundledMagickPath) &&
        string.Equals(Path.GetFullPath(path), Path.GetFullPath(bundledMagickPath), StringComparison.OrdinalIgnoreCase);

    private string? ReadCustomMagickPath()
    {
        try { return JsonSerializer.Deserialize<Settings>(File.ReadAllText(configPath!))?.CustomMagickPath; }
        catch { return null; }
    }

    private void SaveCustomMagickPath(string? path)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(configPath!)!);
            File.WriteAllText(configPath!, JsonSerializer.Serialize(new Settings(path)));
        }
        catch { }
    }

    private void OpenContainingFolder(string path)
    {
        try
        {
            if (File.Exists(path)) Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = true });
            else if (Directory.Exists(path)) Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true });
            else if (!string.IsNullOrWhiteSpace(path) && File.Exists(items.FirstOrDefault(i => i.InputPath == path)?.InputPath))
            {
                var item = items.First(i => i.InputPath == path);
                MessageBox.Show(this, item.Error ?? "No error details available.", "Conversion details", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
        catch { }
    }

    private sealed class QueueItem(string inputPath)
    {
        public string InputPath { get; } = inputPath;
        public string Status { get; set; } = "Ready";
        public string? OutputPath { get; set; }
        public string? Error { get; set; }
    }
    private sealed record Settings(string? CustomMagickPath);
}
