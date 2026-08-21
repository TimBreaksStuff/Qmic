using System.Runtime.InteropServices;

namespace Qmic.UI;

/// The tray icon and its panel. Equivalent of the macOS MenuBarExtra scene.
sealed class TrayApp : ApplicationContext
{
    readonly AudioController controller;
    readonly NotifyIcon trayIcon;
    readonly MenuPanel panel;
    IntPtr iconHandle;
    int hiddenAt;

    public TrayApp()
    {
        var prefs = Preferences.Load();
        controller = new AudioController(prefs);
        panel = new MenuPanel(controller, prefs);
        panel.QuitRequested += Quit;
        panel.VisibleChanged += (_, _) => { if (!panel.Visible) hiddenAt = Environment.TickCount; };

        var menu = new ContextMenuStrip();
        menu.Items.Add("Apply Now", null, (_, _) => { controller.Refresh(); controller.Enforce(); });
        menu.Items.Add("Settings", null, (_, _) => SettingsForm.ShowSingleton(controller, prefs));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Quit", null, (_, _) => Quit());

        trayIcon = new NotifyIcon
        {
            Icon = BuildIcon(),
            Text = "Qmic",
            Visible = true,
            ContextMenuStrip = menu
        };
        trayIcon.MouseUp += (_, e) => { if (e.Button == MouseButtons.Left) Toggle(); };

        // The panel is only built when clicked, so the loop has to start here or
        // it would not run until the user opened the menu.
        controller.Start();
    }

    void Toggle()
    {
        // Clicking the icon deactivates the panel, which hides it; without this
        // the click that should close it would immediately reopen it.
        if (panel.Visible || Environment.TickCount - hiddenAt < 250) panel.Hide();
        else panel.ShowNearTray();
    }

    void Quit()
    {
        controller.Stop();
        trayIcon.Visible = false;
        trayIcon.Dispose();
        if (iconHandle != IntPtr.Zero) DestroyIcon(iconHandle);
        ExitThread();
    }

    /// A three-bar waveform drawn at runtime, so the repo carries no binary
    /// asset. Tray glyphs are monochrome and follow the taskbar theme.
    Icon BuildIcon()
    {
        using var bitmap = new Bitmap(32, 32);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var brush = new SolidBrush(Theme.LightTaskbar ? Color.Black : Color.White);
            int[] heights = [10, 20, 14, 24, 8];
            for (var i = 0; i < heights.Length; i++)
                graphics.FillRectangle(brush, 4 + i * 6, 16 - heights[i] / 2, 3, heights[i]);
        }
        iconHandle = bitmap.GetHicon();
        return Icon.FromHandle(iconHandle);
    }

    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr handle);
}
