namespace Qmic.UI;

sealed class SettingsForm : Form
{
    static SettingsForm? instance;

    public static void ShowSingleton(AudioController controller, Preferences prefs)
    {
        if (instance == null || instance.IsDisposed) instance = new SettingsForm(controller, prefs);
        instance.Show();
        instance.BringToFront();
        instance.Activate();
    }

    readonly AudioController controller;
    readonly Preferences prefs;
    readonly ListBox ignoredList = new();
    readonly Button showButton = new() { Text = "Show", Width = 70 };

    SettingsForm(AudioController controller, Preferences prefs)
    {
        this.controller = controller;
        this.prefs = prefs;

        Text = "Qmic Settings";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(440, 470);
        Font = new Font("Segoe UI", 9f);

        var y = 16;

        Controls.Add(Header("GENERAL", ref y));
        var launch = new CheckBox
        {
            Text = "Launch at login",
            Checked = LoginItem.Enabled,
            Bounds = new Rectangle(20, y, 300, 24)
        };
        launch.CheckedChanged += (_, _) => LoginItem.SetEnabled(launch.Checked);
        Controls.Add(launch);
        y += 36;

        Controls.Add(Header("TIMING", ref y));
        // Bluetooth stacks settle at different speeds; these are the knobs to
        // turn when a device slips through.
        Controls.Add(new Label { Text = "Settle delay", Bounds = new Rectangle(20, y + 3, 120, 20) });
        var settle = Spinner(prefs.SettleDelayMs, 100, 3000, 50, y);
        settle.ValueChanged += (_, _) => { prefs.SettleDelayMs = (int)settle.Value; prefs.Save(); };
        Controls.Add(settle);
        y += 32;

        Controls.Add(new Label { Text = "Re-check after", Bounds = new Rectangle(20, y + 3, 120, 20) });
        var reverify = Spinner(prefs.ReverifyDelayMs, 500, 6000, 100, y);
        reverify.ValueChanged += (_, _) => { prefs.ReverifyDelayMs = (int)reverify.Value; prefs.Save(); };
        Controls.Add(reverify);
        y += 34;

        Controls.Add(new Label
        {
            Text = "After a device connects or disconnects, Qmic waits the settle delay, "
                 + "applies your priorities, then checks once more. Values are milliseconds.",
            Bounds = new Rectangle(20, y, 400, 34),
            ForeColor = SystemColors.GrayText
        });
        y += 44;

        Controls.Add(Header("IGNORED DEVICES", ref y));
        ignoredList.Bounds = new Rectangle(20, y, 320, 140);
        Controls.Add(ignoredList);
        showButton.Location = new Point(350, y);
        showButton.Click += (_, _) =>
        {
            if (ignoredList.SelectedIndex < 0) return;
            controller.SetIgnored(controller.IgnoredRows[ignoredList.SelectedIndex].Id, false);
            RefreshIgnored();
        };
        Controls.Add(showButton);
        y += 154;

        var reset = new Button { Text = "Reset priority lists", Bounds = new Rectangle(20, y, 170, 28) };
        reset.Click += (_, _) =>
        {
            prefs.OutputPriority = [];
            prefs.InputPriority = [];
            prefs.Ignored = [];
            prefs.Seeded = false;
            prefs.Save();
            controller.Refresh();
            RefreshIgnored();
        };
        Controls.Add(reset);

        RefreshIgnored();
    }

    NumericUpDown Spinner(int value, int min, int max, int step, int y) => new()
    {
        Minimum = min,
        Maximum = max,
        Increment = step,
        Value = Math.Clamp(value, min, max),
        Bounds = new Rectangle(150, y, 90, 24)
    };

    Label Header(string text, ref int y)
    {
        var label = new Label
        {
            Text = text,
            Font = new Font("Segoe UI Semibold", 8f),
            ForeColor = SystemColors.GrayText,
            Bounds = new Rectangle(20, y, 300, 18)
        };
        y += 24;
        return label;
    }

    void RefreshIgnored()
    {
        ignoredList.Items.Clear();
        var rows = controller.IgnoredRows;
        if (rows.Count == 0) { ignoredList.Items.Add("None"); showButton.Enabled = false; return; }
        showButton.Enabled = true;
        foreach (var row in rows) ignoredList.Items.Add(row.IsPresent ? row.Name : row.Name + "  (not connected)");
    }
}
