using System.Text.Json.Serialization;

namespace StandUp.Core.Settings;

/// <summary>Stores alert audio preferences.</summary>
public sealed record SoundSettings
{
    /// <summary>Creates the default alert preferences.</summary>
    public SoundSettings() : this(customFileName: null)
    {
    }

    [JsonConstructor]
    internal SoundSettings(bool enabled = true, SoundSource source = SoundSource.Default,
        string? customFileName = null, int volume = 80)
    {
        Enabled = enabled;
        Source = source;
        CustomFileName = customFileName;
        Volume = volume;
    }

    /// <summary>Gets whether alert audio is enabled.</summary>
    public bool Enabled { get; init; }

    /// <summary>Gets the selected sound source.</summary>
    public SoundSource Source { get; init; }

    /// <summary>Gets the file name, relative to the app data sounds directory.</summary>
    public string? CustomFileName { get; init; }

    /// <summary>Gets the alert volume from 0 to 100.</summary>
    public int Volume { get; init; }
}
