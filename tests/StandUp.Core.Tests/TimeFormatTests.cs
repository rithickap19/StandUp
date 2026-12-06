using StandUp.Core.Formatting;
using Xunit;

namespace StandUp.Core.Tests;

public sealed class TimeFormatTests
{
    [Theory]
    [InlineData(-1, "0:00")]
    [InlineData(0, "0:00")]
    [InlineData(59.1, "1:00")]
    [InlineData(60, "1:00")]
    [InlineData(3599.5, "60:00")]
    [InlineData(3600, "60:00")]
    [InlineData(3601, "1:00:01")]
    [InlineData(28800, "8:00:00")]
    public void FormatsRoundedSeconds(double seconds, string expected)
    {
        var remaining = TimeSpan.FromSeconds(seconds);
        Span<char> buffer = stackalloc char[16];

        Assert.True(TimeFormat.TryFormat(remaining, buffer, out var charsWritten));
        Assert.True(buffer[..charsWritten].SequenceEqual(expected.AsSpan()));
        Assert.Equal(expected, TimeFormat.Format(remaining));
    }

    [Fact]
    public void TryFormatUsesCallerBufferWithoutAllocating()
    {
        Span<char> buffer = stackalloc char[8];
        var remaining = TimeSpan.FromMinutes(61);
        TimeFormat.TryFormat(remaining, buffer, out _);
        var before = GC.GetAllocatedBytesForCurrentThread();

        bool formatted = TimeFormat.TryFormat(remaining, buffer, out var charsWritten);

        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
        Assert.True(formatted);
        Assert.Equal(7, charsWritten);
        Assert.False(TimeFormat.TryFormat(remaining, buffer[..6], out charsWritten));
        Assert.Equal(0, charsWritten);
    }
}
