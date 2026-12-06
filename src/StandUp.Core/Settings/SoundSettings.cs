namespace StandUp.Core.Settings;

/// <summary>Stores alert audio preferences.</summary>
public sealed record SoundSettings
{
    /// <summary>Gets whether alert audio is enabled.</summary>
    public bool Enabled { get; init; } = true;

    /// <summary>Gets the selected sound source.</summary>
    public SoundSource Source { get; init; } = SoundSource.Default;

    /// <summary>Gets the file name, relative to the app data sounds directory.</summary>
    public string? CustomFileName { get; init; }

    /// <summary>Gets the alert volume from 0 to 100.</summary>
    public int Volume { get; init; } = 80;
}
