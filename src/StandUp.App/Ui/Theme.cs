using Microsoft.Win32;
using StandUp.App.Platform;
using StandUp.Core.Settings;

namespace StandUp.App.Ui;

internal sealed record Theme(
    Color Surface, Color Hover, Color Pressed, Color Border, Color Text, Color Muted,
    Color Work, Color Break, Color Paused, Color Danger, Color Focus)
{
    private static readonly Theme Light = new(
        Rgb(0xF5F6F8), Rgb(0xE6E8EC), Rgb(0xD8DBE1), Rgb(0xC9CDD4), Rgb(0x111827),
        Rgb(0x4B5563), Rgb(0x2563EB), Rgb(0x15803D), Rgb(0xB45309), Rgb(0xB91C1C), Rgb(0x1D4ED8));

    private static readonly Theme Dark = new(
        Rgb(0x1F2430), Rgb(0x2B3140), Rgb(0x363D4F), Rgb(0x3A4153), Rgb(0xF3F4F6),
        Rgb(0xA1A8B3), Rgb(0x60A5FA), Rgb(0x4ADE80), Rgb(0xFBBF24), Rgb(0xF87171), Rgb(0x93C5FD));

    internal static Theme Resolve(ThemeMode mode, Log log)
    {
        if (SystemInformation.HighContrast)
        {
            return new(SystemColors.Window, SystemColors.Control, SystemColors.ControlLight,
                SystemColors.WindowText, SystemColors.WindowText, SystemColors.WindowText,
                SystemColors.WindowText, SystemColors.WindowText, SystemColors.WindowText,
                SystemColors.WindowText, SystemColors.WindowText);
        }

        if (mode != ThemeMode.System)
        {
            return mode == ThemeMode.Dark ? Dark : Light;
        }

        try
        {
            return Registry.GetValue(
                @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                "AppsUseLightTheme", 1) is 0 ? Dark : Light;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            log.Warn("Couldn't read the Windows appearance preference.", ex);
            return Light;
        }
    }

    private static Color Rgb(int value) => Color.FromArgb(value | unchecked((int)0xFF000000));
}
