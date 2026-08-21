using System.Drawing.Drawing2D;
using Microsoft.Win32;

namespace Qmic.UI;

/// Colours and metrics for the panel. Follows the system light/dark setting,
/// read once at startup — Windows only tells apps about theme changes through a
/// window message, and re-reading on every open is enough.
static class Theme
{
    public static readonly bool Dark = !AppsUseLightTheme();
    public static readonly bool LightTaskbar = SystemUsesLightTheme();

    public static Color Background => Dark ? Color.FromArgb(43, 43, 43) : Color.FromArgb(246, 246, 246);
    public static Color Border => Dark ? Color.FromArgb(70, 70, 70) : Color.FromArgb(210, 210, 210);
    public static Color Text => Dark ? Color.FromArgb(240, 240, 240) : Color.FromArgb(20, 20, 20);
    public static Color Secondary => Dark ? Color.FromArgb(165, 165, 165) : Color.FromArgb(100, 100, 100);
    public static Color Tertiary => Dark ? Color.FromArgb(120, 120, 120) : Color.FromArgb(150, 150, 150);
    public static Color Accent => SystemColors.Highlight;
    public static Color Hover => Dark ? Color.FromArgb(28, 255, 255, 255) : Color.FromArgb(20, 0, 0, 0);
    public static Color Dragged => Dark ? Color.FromArgb(48, 255, 255, 255) : Color.FromArgb(36, 0, 0, 0);

    public static readonly Font DeviceFont = new("Segoe UI", 9.5f);
    public static readonly Font SmallFont = new("Segoe UI", 8f);
    public static readonly Font HeaderFont = new("Segoe UI Semibold", 8f);
    // Segoe MDL2 Assets ships with Windows 10 and 11 and carries the glyphs the
    // shell itself uses: checkmark, speaker, muted speaker, microphone.
    public static readonly Font GlyphFont = new("Segoe MDL2 Assets", 9f);

    public const string GlyphCheck = "\uE73E";
    public const string GlyphVolume = "\uE767";
    public const string GlyphMuted = "\uE74F";
    public const string GlyphMic = "\uE720";

    public static void FillRounded(Graphics graphics, Color color, Rectangle bounds, int radius)
    {
        using var path = new GraphicsPath();
        var diameter = radius * 2;
        path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var brush = new SolidBrush(color);
        graphics.FillPath(brush, path);
        graphics.SmoothingMode = SmoothingMode.Default;
    }

    static bool AppsUseLightTheme() => ThemeFlag("AppsUseLightTheme");
    static bool SystemUsesLightTheme() => ThemeFlag("SystemUsesLightTheme");

    static bool ThemeFlag(string name)
    {
        using var key = Registry.CurrentUser.OpenSubKey(
            @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return key?.GetValue(name) is int value ? value != 0 : true;
    }
}
