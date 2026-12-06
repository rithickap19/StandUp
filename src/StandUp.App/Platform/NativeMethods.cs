using System.Runtime.InteropServices;

namespace StandUp.App.Platform;

internal static partial class NativeMethods
{
    private const uint NcLeftButtonDown = 0x00A1;
    private const int CaptionHit = 2;
    private const uint CornerPreference = 33;
    private const int RoundCorners = 2;

    internal static void StartWindowDrag(nint window)
    {
        ReleaseCapture();
        SendMessage(window, NcLeftButtonDown, CaptionHit, 0);
    }

    internal static void PreferRoundedCorners(nint window)
    {
        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000))
        {
            int preference = RoundCorners;
            DwmSetWindowAttribute(window, CornerPreference, in preference, sizeof(int));
        }
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ReleaseCapture();

    [LibraryImport("user32.dll", EntryPoint = "SendMessageW")]
    private static partial nint SendMessage(nint window, uint message, nint wParam, nint lParam);

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmSetWindowAttribute(nint window, uint attribute, in int value, uint size);
}
