using System.Text.Json;

namespace StandUp.Core.Settings;

/// <summary>Reads the one-time installer preferences using independent field validation.</summary>
public sealed record InstallSeed
{
    /// <summary>Gets the seed schema version.</summary>
    public JsonElement SchemaVersion { get; init; }

    /// <summary>Gets the installer work interval.</summary>
    public JsonElement IntervalMinutes { get; init; }

    /// <summary>Gets the installer break length.</summary>
    public JsonElement BreakMinutes { get; init; }

    /// <summary>Gets the copied sound file name.</summary>
    public JsonElement SoundFile { get; init; }

    /// <summary>Gets the installer startup preference.</summary>
    public JsonElement StartWithWindows { get; init; }

    /// <summary>Merges valid installer preferences over the application defaults.</summary>
    public AppSettings Merge()
    {
        var defaults = new AppSettings();
        if (SchemaVersion.ValueKind != JsonValueKind.Undefined &&
            ReadNumber(SchemaVersion, 1, 1, 0) != 1)
        {
            return defaults;
        }

        var interval = ReadNumber(IntervalMinutes, 2, 480, defaults.IntervalMinutes);
        var breakMinutes = ReadNumber(BreakMinutes, 1, Math.Min(60, interval - 1), defaults.BreakMinutes);
        var soundFile = SoundFile.ValueKind == JsonValueKind.String ? SoundFile.GetString() : null;

        return SettingsValidator.Sanitize(defaults with
        {
            IntervalMinutes = interval,
            BreakMinutes = breakMinutes,
            Sound = SettingsValidator.IsSoundFileName(soundFile)
                ? defaults.Sound with { Source = SoundSource.Custom, CustomFileName = soundFile }
                : defaults.Sound,
            StartWithWindows = StartWithWindows.ValueKind switch
            {
                JsonValueKind.True => true,
                JsonValueKind.False => false,
                _ => defaults.StartWithWindows,
            },
        });
    }

    private static int ReadNumber(JsonElement element, int min, int max, int fallback) =>
        element.ValueKind == JsonValueKind.Number &&
        element.TryGetInt32(out var value) && value >= min && value <= max
            ? value
            : fallback;
}
