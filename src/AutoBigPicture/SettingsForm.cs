using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace AutoBigPicture;

internal sealed class SettingsForm : Form
{
    private const int FieldLabelWidth = 158;
    private const int BrowseButtonWidth = 32;

    private readonly BindingList<DeviceRule> _rules;
    private readonly DataGridView _grid;
    private readonly NumericUpDown _cooldown;
    private readonly NumericUpDown _launchDelay;
    private readonly NumericUpDown _closeDelay;
    private readonly CheckBox _closeOnRemoved;
    private readonly CheckBox _launchOnStart;
    private readonly CheckBox _startSteamIfClosed;
    private readonly CheckBox _onlyWhenSteamRunning;
    private readonly CheckBox _errorNotifications;
    private readonly TextBox _hotkey;
    private readonly ComboBox _monitor;
    private readonly List<string> _monitorIds;
    private readonly TextBox _steamPath;

    public SettingsForm(AppConfig config)
    {
        Config = CloneConfig(config);
        _rules = new BindingList<DeviceRule>(
            Config.DeviceRules.Select(rule => rule.Clone()).ToList());
        (IReadOnlyList<string> monitorIds, IReadOnlyList<string> monitorLabels) =
            SteamWindow.GetMonitorChoices();
        _monitorIds = monitorIds.ToList();

        Text = "Settings - Auto Big Picture";
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(720, 520);
        MinimumSize = new Size(640, 460);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowIcon = false;
        ShowInTaskbar = false;
        Padding = new Padding(12);

        _grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            AutoGenerateColumns = false,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            RowHeadersVisible = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            BackgroundColor = SystemColors.Window,
            GridColor = SystemColors.ControlLight,
        };
        _grid.RowTemplate.Height = 26;
        _grid.Columns.Add(new DataGridViewCheckBoxColumn
        {
            DataPropertyName = nameof(DeviceRule.Enabled),
            HeaderText = "On",
            FillWeight = 8,
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(DeviceRule.Name),
            HeaderText = "Name",
            FillWeight = 30,
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(DeviceRule.Id),
            HeaderText = "Hardware ID",
            FillWeight = 42,
        });
        _grid.Columns.Add(new DataGridViewCheckBoxColumn
        {
            DataPropertyName = nameof(DeviceRule.LaunchOnArrival),
            HeaderText = "Open",
            FillWeight = 10,
        });
        _grid.Columns.Add(new DataGridViewCheckBoxColumn
        {
            DataPropertyName = nameof(DeviceRule.CloseOnRemoval),
            HeaderText = "Close",
            FillWeight = 10,
        });
        _grid.DataSource = _rules;

        _cooldown = new NumericUpDown { Minimum = 0, Maximum = AppLimits.MaxCooldownSeconds, Value = Config.CooldownSeconds };
        _launchDelay = new NumericUpDown { Minimum = 0, Maximum = AppLimits.MaxDelaySeconds, Value = Config.LaunchDelaySeconds };
        _closeDelay = new NumericUpDown { Minimum = 0, Maximum = AppLimits.MaxDelaySeconds, Value = Config.CloseDelaySeconds };
        _closeOnRemoved = new CheckBox
        {
            Text = "Close Big Picture when controller docks",
            Checked = Config.CloseOnControllerRemoved,
        };
        _launchOnStart = new CheckBox
        {
            Text = "Open on startup if controller is connected",
            Checked = Config.LaunchOnStartIfConnected,
        };
        _startSteamIfClosed = new CheckBox
        {
            Text = "Start Steam if it is closed",
            Checked = Config.StartSteamIfClosed,
        };
        _onlyWhenSteamRunning = new CheckBox
        {
            Text = "Only open when Steam is already running",
            Checked = Config.OnlyWhenSteamRunning,
        };
        _errorNotifications = new CheckBox
        {
            Text = "Show tray notifications on errors",
            Checked = Config.ShowErrorNotifications,
        };
        _hotkey = new TextBox { Text = Config.Hotkey };
        _monitor = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        _monitor.Items.Add("Don't change");
        for (int index = 0; index < monitorLabels.Count; index++)
        {
            _monitor.Items.Add(monitorLabels[index]);
        }

        int configuredMonitor = _monitorIds.IndexOf(Config.BigPictureMonitorId) + 1;
        _monitor.SelectedIndex = configuredMonitor > 0 && configuredMonitor < _monitor.Items.Count
            ? configuredMonitor
            : 0;
        _steamPath = new TextBox { Text = Config.SteamPath };

        _onlyWhenSteamRunning.CheckedChanged += (_, _) =>
            _startSteamIfClosed.Enabled = !_onlyWhenSteamRunning.Checked;
        _startSteamIfClosed.Enabled = !_onlyWhenSteamRunning.Checked;

        var tabs = new TabControl { Dock = DockStyle.Fill };
        tabs.TabPages.Add(CreateControllersPage());
        tabs.TabPages.Add(CreateBehaviorPage());

        var bottom = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            FlowDirection = FlowDirection.RightToLeft,
            Height = 44,
            Padding = new Padding(0, 6, 0, 0),
        };
        SaveButton = new Button { Text = "Save", Size = new Size(88, 30) };
        SaveButton.Click += (_, _) => Save();
        CancelButtonField = new Button
        {
            Text = "Cancel",
            Size = new Size(88, 30),
            DialogResult = DialogResult.Cancel,
        };
        bottom.Controls.Add(SaveButton);
        bottom.Controls.Add(CancelButtonField);

        AcceptButton = SaveButton;
        CancelButton = CancelButtonField;

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1 };
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        root.Controls.Add(tabs, 0, 0);
        root.Controls.Add(bottom, 0, 1);
        Controls.Add(root);
    }

    public AppConfig Config { get; private set; }

    private Button SaveButton { get; }

    private Button CancelButtonField { get; }

    private TabPage CreateControllersPage()
    {
        var page = new TabPage("Controllers") { Padding = new Padding(12) };
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1 };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));

        var hint = new Label
        {
            Text = "Windows hardware IDs are matched as text. A VID/PID pair is usually enough.",
            Dock = DockStyle.Fill,
            ForeColor = SystemColors.GrayText,
            TextAlign = ContentAlignment.MiddleLeft,
        };

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
        };
        var addButton = new Button { Text = "Add rule", Size = new Size(92, 28) };
        addButton.Click += (_, _) => _rules.Add(new DeviceRule
        {
            Name = "New controller",
            Id = "VID_0000&PID_0000",
        });
        var removeButton = new Button { Text = "Remove", Size = new Size(84, 28) };
        removeButton.Click += (_, _) => RemoveSelectedRule();
        _grid.SelectionChanged += (_, _) =>
            removeButton.Enabled = _grid.CurrentRow?.DataBoundItem is DeviceRule;
        removeButton.Enabled = false;
        buttons.Controls.Add(addButton);
        buttons.Controls.Add(removeButton);

        root.Controls.Add(hint, 0, 0);
        root.Controls.Add(_grid, 0, 1);
        root.Controls.Add(buttons, 0, 2);
        page.Controls.Add(root);
        return page;
    }

    private TabPage CreateBehaviorPage()
    {
        var page = new TabPage("Behavior") { Padding = new Padding(12), AutoScroll = true };

        var triggers = CreateFieldPanel();
        AddField(triggers, "Open after connect (sec)", _launchDelay, 26);
        AddField(triggers, "Close after dock (sec)", _closeDelay, 26);
        AddField(triggers, "Minimum cooldown (sec)", _cooldown, 26);
        AddCheck(triggers, _closeOnRemoved);
        AddCheck(triggers, _launchOnStart);

        var steam = CreateFieldPanel(FieldLabelWidth - BrowseButtonWidth);
        AddField(steam, "Open Big Picture on", _monitor, 26);
        AddField(steam, "Steam executable", CreateSteamPathField(), 26);
        AddCheck(steam, _startSteamIfClosed);
        AddCheck(steam, _onlyWhenSteamRunning);
        AddCheck(steam, _errorNotifications);

        var hotkey = CreateFieldPanel();
        AddField(hotkey, "Launch Big Picture", _hotkey, 26);
        AddHint(hotkey, $"Example: {AppLimits.DefaultHotkey}");

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 1,
            RowCount = 3,
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.Controls.Add(CreateSection("Triggers", triggers), 0, 0);
        root.Controls.Add(CreateSection("Steam", steam), 0, 1);
        root.Controls.Add(CreateSection("Hotkey", hotkey), 0, 2);
        page.Controls.Add(root);
        return page;
    }

    private Control CreateSteamPathField()
    {
        var field = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
            ColumnCount = 2,
            RowCount = 1,
        };
        field.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        field.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, BrowseButtonWidth));
        var browse = new Button { Text = "...", Size = new Size(28, 23), Margin = Padding.Empty };
        browse.Click += (_, _) => BrowseSteamExecutable();
        _steamPath.Dock = DockStyle.Fill;
        field.Controls.Add(_steamPath, 0, 0);
        field.Controls.Add(browse, 1, 0);
        return field;
    }

    private void BrowseSteamExecutable()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Select Steam executable",
            Filter = "Steam executable (steam.exe)|steam.exe|Executable files (*.exe)|*.exe",
            FileName = _steamPath.Text,
        };
        try
        {
            if (!string.IsNullOrWhiteSpace(_steamPath.Text) && File.Exists(_steamPath.Text))
            {
                dialog.InitialDirectory = Path.GetDirectoryName(_steamPath.Text) ?? "";
            }
        }
        catch (Exception error) when (
            error is ArgumentException or NotSupportedException or PathTooLongException or IOException)
        {
        }

        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            _steamPath.Text = dialog.FileName;
        }
    }

    private static GroupBox CreateSection(string title, TableLayoutPanel content)
    {
        return new GroupBox
        {
            Text = title,
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(10, 8, 10, 8),
            Margin = new Padding(0, 0, 0, 8),
            Controls = { content },
        };
    }

    private static TableLayoutPanel CreateFieldPanel(int labelWidth = FieldLabelWidth)
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            Margin = Padding.Empty,
            ColumnCount = 2,
            RowCount = 0,
        };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, labelWidth));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        return panel;
    }

    private static void AddField(TableLayoutPanel panel, string label, Control control, int height)
    {
        int row = panel.RowCount++;
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
        var labelControl = new Label
        {
            Text = label,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(0, 0, 8, 0),
        };
        control.Dock = DockStyle.Fill;
        control.Margin = new Padding(0, 2, 0, 2);
        panel.Controls.Add(labelControl, 0, row);
        panel.Controls.Add(control, 1, row);
    }

    private static void AddCheck(TableLayoutPanel panel, CheckBox check)
    {
        int row = panel.RowCount++;
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        check.Dock = DockStyle.Fill;
        check.TextAlign = ContentAlignment.MiddleLeft;
        check.Margin = new Padding(0, 1, 0, 1);
        panel.Controls.Add(check, 0, row);
        panel.SetColumnSpan(check, 2);
    }

    private static void AddHint(TableLayoutPanel panel, string text)
    {
        int row = panel.RowCount++;
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        var hint = new Label
        {
            Text = text,
            Dock = DockStyle.Fill,
            ForeColor = SystemColors.GrayText,
            TextAlign = ContentAlignment.MiddleLeft,
        };
        panel.Controls.Add(hint, 0, row);
        panel.SetColumnSpan(hint, 2);
    }

    private static AppConfig CloneConfig(AppConfig config) => ConfigValidator.Normalize(config);

    private void RemoveSelectedRule()
    {
        if (_grid.CurrentRow?.DataBoundItem is not DeviceRule rule)
        {
            return;
        }

        int index = _rules.IndexOf(rule);
        if (index >= 0)
        {
            _rules.RemoveAt(index);
        }
    }

    private void Save()
    {
        _grid.EndEdit();
        if (BindingContext is { } context)
        {
            context[_rules]?.EndCurrentEdit();
        }

        if (!HotkeyParser.TryParse(_hotkey.Text, out _, out _))
        {
            MessageBox.Show(this, $"Use a hotkey like {AppLimits.DefaultHotkey}.", "Invalid hotkey", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (!SteamPathValidator.TryNormalize(_steamPath.Text, out string steamPath, out string? steamPathError))
        {
            MessageBox.Show(this, steamPathError ?? "Enter a valid Steam path.", "Invalid Steam path", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (!_rules.Any(RulePolicy.IsUsable))
        {
            MessageBox.Show(this, "Add at least one device rule.", "No device rules", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        Config.DeviceRules = _rules.Select(rule => rule.Clone()).ToList();
        Config.CooldownSeconds = (int)_cooldown.Value;
        Config.LaunchDelaySeconds = (int)_launchDelay.Value;
        Config.CloseDelaySeconds = (int)_closeDelay.Value;
        Config.CloseOnControllerRemoved = _closeOnRemoved.Checked;
        Config.LaunchOnStartIfConnected = _launchOnStart.Checked;
        Config.StartSteamIfClosed = _startSteamIfClosed.Checked;
        Config.OnlyWhenSteamRunning = _onlyWhenSteamRunning.Checked;
        Config.ShowErrorNotifications = _errorNotifications.Checked;
        Config.Hotkey = _hotkey.Text.Trim();
        Config.BigPictureMonitorId = _monitor.SelectedIndex <= 0
            ? ""
            : _monitorIds[_monitor.SelectedIndex - 1];
        Config.SteamPath = steamPath;
        Config = ConfigValidator.Normalize(Config);

        DialogResult = DialogResult.OK;
        Close();
    }
}
