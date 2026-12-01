using System.Drawing;
using System.Windows.Forms;

namespace AutoBigPicture;

internal sealed class DiagnosticsForm : Form
{
    private const int MaxRows = 500;
    private readonly UiDispatcher _ui;
    private readonly ListView _events;
    private readonly Font _font = new("Consolas", 9F);

    public DiagnosticsForm()
    {
        Text = "Auto Big Picture - Diagnostics";
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(900, 520);
        MinimumSize = new Size(600, 300);

        _events = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            GridLines = true,
            HideSelection = false,
            Font = _font,
        };
        _events.Columns.Add("Time", 90);
        _events.Columns.Add("Event", 760);

        var buttons = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 44,
        };
        var clearButton = new Button { Text = "Clear", Size = new Size(90, 28), Location = new Point(10, 8) };
        clearButton.Click += (_, _) => _events.Items.Clear();
        var closeButton = new Button { Text = "Close", Size = new Size(90, 28), Location = new Point(110, 8) };
        closeButton.Click += (_, _) => Close();
        buttons.Controls.Add(clearButton);
        buttons.Controls.Add(closeButton);

        Controls.Add(_events);
        Controls.Add(buttons);
        _ui = new UiDispatcher(this);
    }

    public void Add(string message)
    {
        if (IsDisposed)
        {
            return;
        }

        _ui.Post(() => AddCore(message));
    }

    private void AddCore(string message)
    {
        if (IsDisposed)
        {
            return;
        }

        var item = new ListViewItem(DateTime.Now.ToString("HH:mm:ss"));
        item.SubItems.Add(message);
        _events.Items.Insert(0, item);
        while (_events.Items.Count > MaxRows)
        {
            _events.Items.RemoveAt(_events.Items.Count - 1);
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
