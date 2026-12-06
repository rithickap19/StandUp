using StandUp.Core.Settings;
using Xunit;

namespace StandUp.Core.Tests;

public sealed class AppSettingsTests
{
    [Fact]
    public void NewSettingsUseDefaultScheduleAndSound()
    {
        var settings = new AppSettings();

        Assert.Equal(60, settings.IntervalMinutes);
        Assert.Equal(5, settings.BreakMinutes);
        Assert.Equal(SoundSource.Default, settings.Sound.Source);
        Assert.True(settings.Sound.Enabled);
        Assert.Equal(80, settings.Sound.Volume);
    }
}
