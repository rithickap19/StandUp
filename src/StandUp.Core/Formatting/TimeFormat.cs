using System.Globalization;

namespace StandUp.Core.Formatting;

/// <summary>Formats countdowns with seconds rounded up.</summary>
public static class TimeFormat
{
    /// <summary>Returns the remaining time as a display string.</summary>
    public static string Format(TimeSpan remaining)
    {
        Span<char> buffer = stackalloc char[16];
        TryFormat(remaining, buffer, out var charsWritten);
        return new string(buffer[..charsWritten]);
    }

    /// <summary>Writes the remaining time into the supplied buffer.</summary>
    public static bool TryFormat(TimeSpan remaining, Span<char> destination, out int charsWritten)
    {
        var ticks = Math.Max(0, remaining.Ticks);
        var seconds = Math.DivRem(ticks, TimeSpan.TicksPerSecond, out var remainder);
        if (remainder != 0)
        {
            seconds++;
        }

        bool showHours = seconds > 3600;
        int suffixLength = showHours ? 6 : 3;
        long leading = showHours ? seconds / 3600 : seconds / 60;
        if (destination.Length <= suffixLength ||
            !leading.TryFormat(destination[..^suffixLength], out var leadingLength, provider: CultureInfo.InvariantCulture))
        {
            charsWritten = 0;
            return false;
        }

        var suffix = destination[leadingLength..];
        if (showHours)
        {
            WritePair(suffix, seconds / 60 % 60);
            suffix = suffix[3..];
        }

        WritePair(suffix, seconds % 60);
        charsWritten = leadingLength + suffixLength;
        return true;
    }

    private static void WritePair(Span<char> destination, long value)
    {
        destination[0] = ':';
        destination[1] = (char)('0' + value / 10);
        destination[2] = (char)('0' + value % 10);
    }
}
