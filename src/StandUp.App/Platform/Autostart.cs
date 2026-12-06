using Microsoft.Win32;

namespace StandUp.App.Platform;

internal sealed class Autostart(Log log)
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private static string Command => $"\"{Application.ExecutablePath}\" --autostart";

    internal bool IsEnabled(bool fallback)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(Application.ProductName!) is string entry &&
                string.Equals(entry, Command, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            log.Warn("Couldn't read the Windows startup entry.", ex);
            return fallback;
        }
    }

    internal bool TrySetEnabled(bool enabled)
    {
        try
        {
            if (enabled)
            {
                using var key = Registry.CurrentUser.CreateSubKey(RunKey);
                key.SetValue(Application.ProductName!, Command, RegistryValueKind.String);
            }
            else
            {
                using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
                key?.DeleteValue(Application.ProductName!, throwOnMissingValue: false);
            }

            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            log.Warn("Couldn't change the Windows startup entry.", ex);
            return false;
        }
    }
}
