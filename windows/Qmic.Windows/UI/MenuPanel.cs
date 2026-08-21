using Qmic.Audio;

namespace Qmic.UI;

/// The panel the tray icon opens: one priority list per direction, the level
/// controls for the current defaults, and the footer actions.
sealed class MenuPanel : Form
{
    const int PanelWidth = 312;
    const int Pad = 10;

    readonly AudioController controller;
    readonly Preferences prefs;
    readonly Section output;
    readonly Section input;
    readonly FlatButton applyButton;
    readonly FlatButton settingsButton;
    readonly FlatButton quitButton;
    readonly Panel separator1 = Hairline();
    readonly Panel separator2 = Hairline();

    public event Action? QuitRequested;

    public MenuPanel(AudioController controller, Preferences prefs)
    {
        this.controller = controller;
        this.prefs = prefs;

        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        BackColor = Theme.Background;
        Width = PanelWidth;
        KeyPreview = true;

        output = new Section(Direction.Output, "drag to reorder");
        input = new Section(Direction.Input, "drag to reorder");

        applyButton = new FlatButton("Apply Now", Theme.DeviceFont, Theme.Accent);
        applyButton.Click += (_, _) => { controller.Refresh(); controller.Enforce(); };
        settingsButton = new FlatButton("Settings", Theme.DeviceFont, Theme.Text);
        settingsButton.Click += (_, _) => { Hide(); SettingsForm.ShowSingleton(controller, prefs); };
        quitButton = new FlatButton("Quit", Theme.DeviceFont, Theme.Text);
        quitButton.Click += (_, _) => QuitRequested?.Invoke();

        foreach (var section in new[] { output, input }) Wire(section);
        Controls.AddRange([separator1, separator2, applyButton, settingsButton, quitButton]);
        controller.Changed += OnControllerChanged;
    }

    void Wire(Section section)
    {
        Controls.AddRange([section.Title, section.Hint, section.List, section.Glyph, section.Slider]);
        section.List.RowSelected += id => controller.Select(section.Direction, id);
        section.List.RowPromoted += id => controller.Promote(section.Direction, id);
        section.List.RowIgnored += id => controller.SetIgnored(id, true);
        section.List.RowMoved += (from, to) => controller.Move(section.Direction, from, to);
        section.Slider.ValueChanged += value =>
        {
            if (section.Direction == Direction.Output) controller.SetOutputVolume(value);
            else controller.SetInputVolume(value);
        };
        if (section.Direction == Direction.Output)
            section.Glyph.Click += (_, _) => controller.SetOutputMuted(!controller.OutputMuted);
    }

    void OnControllerChanged()
    {
        if (!Visible) return;
        RefreshContent();
        Relayout();
    }

    public void ShowNearTray()
    {
        controller.Refresh();
        RefreshContent();
        Relayout();

        var screen = Screen.FromPoint(Cursor.Position).WorkingArea;
        var x = Math.Clamp(Cursor.Position.X - PanelWidth / 2, screen.Left + 8, screen.Right - PanelWidth - 8);
        Location = new Point(x, screen.Bottom - Height - 8);
        Show();
        Activate();
    }

    void RefreshContent()
    {
        output.List.SetRows(controller.Rows(Direction.Output));
        input.List.SetRows(controller.Rows(Direction.Input));

        output.ShowLevels = controller.CanControlOutputVolume || controller.CanMuteOutput;
        output.Glyph.Text = controller.OutputMuted ? Theme.GlyphMuted : Theme.GlyphVolume;
        output.Glyph.Enabled = controller.CanMuteOutput;
        output.Slider.Value = controller.OutputVolume ?? 0;
        output.Slider.Enabled = controller.CanControlOutputVolume;

        input.ShowLevels = controller.CanControlInputVolume;
        input.Glyph.Text = Theme.GlyphMic;
        input.Glyph.Enabled = false;
        input.Slider.Value = controller.InputVolume ?? 0;
        input.Slider.Enabled = controller.CanControlInputVolume;
    }

    void Relayout()
    {
        var width = PanelWidth - 2 * Pad;
        var y = Pad;

        foreach (var section in new[] { output, input })
        {
            section.Title.Bounds = new Rectangle(Pad + 8, y, width / 2, 16);
            section.Hint.Bounds = new Rectangle(Pad + width / 2, y, width / 2 - 8, 16);
            y += 22;

            section.List.Bounds = new Rectangle(Pad, y, width, section.List.PreferredHeight);
            y += section.List.PreferredHeight;

            section.Glyph.Visible = section.ShowLevels;
            section.Slider.Visible = section.ShowLevels;
            if (section.ShowLevels)
            {
                y += 8;
                section.Glyph.Bounds = new Rectangle(Pad + 4, y, 22, 20);
                section.Slider.Bounds = new Rectangle(Pad + 32, y + 1, width - 36, 18);
                y += 22;
            }

            var separator = section == output ? separator1 : separator2;
            y += 8;
            separator.Bounds = new Rectangle(Pad + 6, y, width - 12, 1);
            y += 9;
        }

        // The second hairline sits above the footer rather than between sections.
        applyButton.Location = new Point(Pad + 4, y);
        quitButton.Location = new Point(PanelWidth - Pad - 4 - quitButton.Width, y);
        settingsButton.Location = new Point(quitButton.Left - settingsButton.Width - 2, y);
        y += applyButton.Height + Pad;

        Height = y;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var pen = new Pen(Theme.Border);
        e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }

    protected override void OnDeactivate(EventArgs e) => Hide();

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape) Hide();
    }

    static Panel Hairline() => new() { BackColor = Theme.Border, Height = 1 };

    sealed class Section
    {
        public readonly Direction Direction;
        public readonly Label Title;
        public readonly Label Hint;
        public readonly DeviceListControl List = new();
        public readonly FlatButton Glyph;
        public readonly SliderControl Slider = new();
        public bool ShowLevels;

        public Section(Direction direction, string hint)
        {
            Direction = direction;
            Title = new Label
            {
                Text = direction.Title().ToUpperInvariant(),
                Font = Theme.HeaderFont,
                ForeColor = Theme.Secondary,
                AutoSize = false
            };
            Hint = new Label
            {
                Text = hint,
                Font = Theme.SmallFont,
                ForeColor = Theme.Tertiary,
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleRight
            };
            Glyph = new FlatButton(Theme.GlyphVolume, Theme.GlyphFont, Theme.Secondary);
        }
    }
}
