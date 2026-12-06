using System.Text.Json;
using StandUp.Core.Settings;
using Xunit;

namespace StandUp.Core.Tests;

public sealed class SettingsTests
{
    [Theory]
    [InlineData(0, 5, "intervalMinutes")]
    [InlineData(481, 5, "intervalMinutes")]
    [InlineData(60, 0, "breakMinutes")]
    [InlineData(480, 61, "breakMinutes")]
    [InlineData(5, 5, "breakMinutes")]
    public void RejectsInvalidTiming(int interval, int pause, string field)
    {
        var errors = SettingsValidator.Validate(new AppSettings { IntervalMinutes = interval, BreakMinutes = pause });
        Assert.Contains(errors, error => error.Field == field);
    }

    [Theory]
    [InlineData("../alert.wav")]
    [InlineData(@"sounds\alert.wav")]
    [InlineData("sounds/alert.wav")]
    [InlineData("C:alert.wav")]
    [InlineData("alert.ogg")]
    public void SanitizesInvalidTimingAndSound(string fileName)
    {
        var settings = new AppSettings
        {
            IntervalMinutes = 1,
            BreakMinutes = 120,
            Sound = new() { Source = SoundSource.Custom, CustomFileName = fileName, Volume = 120 },
        };

        var result = SettingsValidator.Sanitize(settings);

        Assert.Equal(2, result.IntervalMinutes);
        Assert.Equal(1, result.BreakMinutes);
        Assert.Equal(100, result.Sound.Volume);
        Assert.Equal(SoundSource.Default, result.Sound.Source);
        Assert.Null(result.Sound.CustomFileName);
    }

    [Fact]
    public void SettingsRoundTripWithCamelCaseNamesAndStringEnums()
    {
        var settings = new AppSettings { Theme = ThemeMode.Dark, Sound = new() { Source = SoundSource.Custom, CustomFileName = "chime.wav" } };
        var metadata = SettingsJsonContext.Default.AppSettings;
        var json = JsonSerializer.Serialize(settings, metadata);

        Assert.Contains("\"theme\": \"dark\"", json, StringComparison.Ordinal);
        Assert.Contains("\"source\": \"custom\"", json, StringComparison.Ordinal);
        Assert.Equal(settings, JsonSerializer.Deserialize(json, metadata));
    }

    [Fact]
    public void PartialSettingsKeepValidFieldsAndDefaultUnknownEnums()
    {
        const string json = """{"intervalMinutes":45,"sound":{"source":"unknown","volume":25},"theme":"future","extra":1,"window":null}""";
        var settings = SettingsValidator.Sanitize(JsonSerializer.Deserialize(json, SettingsJsonContext.Default.AppSettings)!);

        Assert.Equal(45, settings.IntervalMinutes);
        Assert.Equal(5, settings.BreakMinutes);
        Assert.Equal(25, settings.Sound.Volume);
        Assert.Equal(SoundSource.Default, settings.Sound.Source);
        Assert.Equal(ThemeMode.System, settings.Theme);
        Assert.Equal(new WindowPlacement(), settings.Window);
    }
}
