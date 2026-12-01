using System.Drawing;
using System.Windows.Forms;

namespace AutoBigPicture;

internal sealed class LogViewerForm : Form
{
    private readonly UiDispatcher _ui;
    private readonly string _logPath;
    private readonly TextBox _text;
    private readonly Font _font = new("Consolas", 9F);

    public LogViewerForm(string logPath)
    {
        _logPath = logPath;
        Text = "Auto Big Picture - Log";
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(900, 600);
        MinimumSize = new Size(600, 300);

        _text = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Both,
            WordWrap = false,
            Font = _font,
        };

        var buttons = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 44,
        };
        var refreshButton = new Button { Text = "Refresh", Size = new Size(90, 28), Location = new Point(10, 8) };
        refreshButton.Click += (_, _) => RefreshLog();
        var saveButton = new Button { Text = "Save as...", Size = new Size(90, 28), Location = new Point(110, 8) };
        saveButton.Click += (_, _) => SaveLog();
        var closeButton = new Button { Text = "Close", Size = new Size(90, 28), Location = new Point(210, 8) };
        closeButton.Click += (_, _) => Close();
        buttons.Controls.Add(refreshButton);
        buttons.Controls.Add(saveButton);
        buttons.Controls.Add(closeButton);

        Controls.Add(_text);
        Controls.Add(buttons);
        _ui = new UiDispatcher(this);
        RefreshLog();
    }

    public void RefreshLog()
    {
        if (IsDisposed)
        {
            return;
        }

        _ui.Post(RefreshLogCore);
    }

    private void RefreshLogCore()
    {
        if (IsDisposed)
        {
            return;
        }

        _text.Text = File.Exists(_logPath) ? File.ReadAllText(_logPath) : "";
        _text.SelectionStart = _text.TextLength;
        _text.ScrollToCaret();
    }

    private void SaveLog()
    {
        using var dialog = new SaveFileDialog
        {
            FileName = "auto-big-picture.log",
            Filter = "Log files (*.log)|*.log|Text files (*.txt)|*.txt",
        };
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            File.WriteAllText(dialog.FileName, _text.Text);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _font.Dispose();
        }

        base.Dispose(disposing);
    }
}
