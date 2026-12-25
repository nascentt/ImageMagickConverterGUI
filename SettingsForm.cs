using System.Drawing;

namespace ImageMagickGui;

internal sealed class SettingsForm : Form
{
    private readonly RadioButton bundledRadio = new();
    private readonly RadioButton customRadio = new();
    private readonly TextBox customPathBox = new();
    private readonly Button browseButton = new();
    private readonly string bundledPath;

    public string? CustomMagickPath { get; private set; }

    public SettingsForm(string? customMagickPath, string bundledMagickPath)
    {
        bundledPath = bundledMagickPath;
        Text = "Settings — ImageMagick Converter GUI";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(620, 340);
        MinimumSize = new Size(560, 320);
        BackColor = ColorTranslator.FromHtml("#F4F6FA");
        Font = new Font("Segoe UI", 9.5F);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = new Padding(22, 18, 22, 18), BackColor = BackColor };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        Controls.Add(root);

        var heading = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0) };
        heading.Controls.Add(new Label { Text = "ImageMagick engine", AutoSize = true, Font = new Font("Segoe UI", 16, FontStyle.Bold), ForeColor = ColorTranslator.FromHtml("#172033"), Margin = new Padding(0) });
        heading.Controls.Add(new Label { Text = "Choose which ImageMagick installation the converter runs.", AutoSize = true, ForeColor = ColorTranslator.FromHtml("#68758A"), Margin = new Padding(1, 1, 0, 0) });
        root.Controls.Add(heading, 0, 0);

        bundledRadio.Text = "Use the app's bundled ImageMagick (recommended)";
        bundledRadio.AutoSize = true;
        bundledRadio.ForeColor = ColorTranslator.FromHtml("#172033");
        bundledRadio.Anchor = AnchorStyles.Left;
        bundledRadio.Margin = new Padding(0, 8, 0, 0);
        bundledRadio.Enabled = File.Exists(bundledMagickPath);
        bundledRadio.Checked = bundledRadio.Enabled && (string.IsNullOrWhiteSpace(customMagickPath) || !File.Exists(customMagickPath));
        root.Controls.Add(bundledRadio, 0, 1);

        customRadio.Text = "Use a different magick.exe";
        customRadio.AutoSize = true;
        customRadio.ForeColor = ColorTranslator.FromHtml("#172033");
        customRadio.Anchor = AnchorStyles.Left;
        customRadio.Margin = new Padding(0, 8, 0, 0);
        customRadio.Checked = !bundledRadio.Checked;
        root.Controls.Add(customRadio, 0, 2);

        var pathRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(22, 0, 0, 0) };
        pathRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        pathRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        customPathBox.Dock = DockStyle.Fill;
        customPathBox.BorderStyle = BorderStyle.FixedSingle;
        customPathBox.Font = Font;
        customPathBox.PlaceholderText = "Browse to magick.exe";
        customPathBox.Text = customMagickPath ?? string.Empty;
        customPathBox.Margin = new Padding(0, 4, 8, 4);
        pathRow.Controls.Add(customPathBox, 0, 0);
        browseButton.Text = "Browse…";
        browseButton.AutoSize = true;
        browseButton.Height = 32;
        browseButton.FlatStyle = FlatStyle.Flat;
        browseButton.FlatAppearance.BorderColor = ColorTranslator.FromHtml("#E3E8F0");
        browseButton.BackColor = Color.White;
        browseButton.ForeColor = ColorTranslator.FromHtml("#172033");
        browseButton.Cursor = Cursors.Hand;
        browseButton.Margin = new Padding(0, 2, 0, 0);
        browseButton.Click += (_, _) => BrowseForMagick();
        pathRow.Controls.Add(browseButton, 1, 0);
        root.Controls.Add(pathRow, 0, 3);

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, Margin = new Padding(0, 8, 0, 0) };
        var save = new Button { Text = "Save settings", Width = 124, Height = 34, FlatStyle = FlatStyle.Flat, BackColor = ColorTranslator.FromHtml("#4F46E5"), ForeColor = Color.White, Font = new Font(Font, FontStyle.Bold), Cursor = Cursors.Hand, Margin = new Padding(0) };
        save.FlatAppearance.BorderSize = 0;
        save.Click += (_, _) => SaveAndClose();
        var cancel = new Button { Text = "Cancel", Width = 86, Height = 34, FlatStyle = FlatStyle.Flat, BackColor = Color.White, ForeColor = ColorTranslator.FromHtml("#172033"), Cursor = Cursors.Hand, Margin = new Padding(0, 0, 8, 0) };
        cancel.FlatAppearance.BorderColor = ColorTranslator.FromHtml("#E3E8F0");
        cancel.DialogResult = DialogResult.Cancel;
        buttons.Controls.Add(save);
        buttons.Controls.Add(cancel);
        root.Controls.Add(buttons, 0, 4);

        AcceptButton = save;
        CancelButton = cancel;
        bundledRadio.CheckedChanged += (_, _) => UpdateCustomPathControls();
        customRadio.CheckedChanged += (_, _) => UpdateCustomPathControls();
        UpdateCustomPathControls();
    }

    private void UpdateCustomPathControls()
    {
        var enabled = customRadio.Checked;
        customPathBox.Enabled = enabled;
        browseButton.Enabled = enabled;
    }

    private void BrowseForMagick()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Choose an ImageMagick executable",
            Filter = "ImageMagick executable (magick.exe)|magick.exe|Executable files (*.exe)|*.exe",
            CheckFileExists = true
        };
        if (File.Exists(customPathBox.Text)) dialog.InitialDirectory = Path.GetDirectoryName(customPathBox.Text);
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            customPathBox.Text = dialog.FileName;
            customRadio.Checked = true;
        }
    }

    private void SaveAndClose()
    {
        if (customRadio.Checked)
        {
            var path = customPathBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                MessageBox.Show(this, "Choose an existing magick.exe, or select the bundled ImageMagick option.", "ImageMagick path required", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            CustomMagickPath = Path.GetFullPath(path);
        }
        else
        {
            if (!File.Exists(bundledPath))
            {
                MessageBox.Show(this, "The bundled ImageMagick executable is missing. Choose another magick.exe.", "Bundled engine not found", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            CustomMagickPath = null;
        }
        DialogResult = DialogResult.OK;
        Close();
    }
}
