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

    [LibraryImport("user32.dll", EntryPoint = "RegisterWindowMessageW", StringMarshalling = StringMarshalling.Utf16)]
    internal static partial uint RegisterWindowMessage(string name);

    [LibraryImport("user32.dll", EntryPoint = "PostMessageW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool PostMessage(nint window, uint message, nint wParam, nint lParam);

    internal static void TrimCurrentWorkingSet() =>
        SetProcessWorkingSetSize(new nint(-1), nuint.MaxValue, nuint.MaxValue);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetProcessWorkingSetSize(nint process, nuint minimum, nuint maximum);

    internal static unsafe uint MciCommand(string command, Span<char> response)
    {
        fixed (char* output = response)
        {
            return MciSendString(command, output, (uint)response.Length, 0);
        }
    }

    [LibraryImport("winmm.dll", EntryPoint = "mciSendStringW", StringMarshalling = StringMarshalling.Utf16)]
    private static unsafe partial uint MciSendString(string command, char* output, uint length, nint callback);
}
