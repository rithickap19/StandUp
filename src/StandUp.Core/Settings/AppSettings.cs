using System.Text.Json.Serialization;

namespace StandUp.Core.Settings;

/// <summary>Stores the application's versioned preferences.</summary>
public sealed record AppSettings
{
    /// <summary>Creates the default preferences.</summary>
    public AppSettings() : this(sound: null)
    {
    }

    [JsonConstructor]
    internal AppSettings(int schemaVersion = 1, int intervalMinutes = 60, int breakMinutes = 5,
        SoundSettings? sound = null, bool startWithWindows = true, bool startMinimizedOnLogin = true,
        bool alwaysOnTop = true, bool showWidgetOnBreak = true, bool lowMemoryMode = true,
        ThemeMode theme = ThemeMode.System, WindowPlacement? window = null)
    {
        SchemaVersion = schemaVersion;
        IntervalMinutes = intervalMinutes;
        BreakMinutes = breakMinutes;
        Sound = sound ?? new();
        StartWithWindows = startWithWindows;
        StartMinimizedOnLogin = startMinimizedOnLogin;
        AlwaysOnTop = alwaysOnTop;
        ShowWidgetOnBreak = showWidgetOnBreak;
        LowMemoryMode = lowMemoryMode;
        Theme = theme;
        Window = window ?? new();
    }

    /// <summary>Gets the persisted schema version.</summary>
    public int SchemaVersion { get; init; }

    /// <summary>Gets the work interval in minutes.</summary>
    public int IntervalMinutes { get; init; }

    /// <summary>Gets the break length in minutes.</summary>
    public int BreakMinutes { get; init; }

    /// <summary>Gets the alert sound preferences.</summary>
    public SoundSettings Sound { get; init; }

    /// <summary>Gets whether to launch at Windows sign-in.</summary>
    public bool StartWithWindows { get; init; }

    /// <summary>Gets whether sign-in launches start in the tray.</summary>
    public bool StartMinimizedOnLogin { get; init; }

    /// <summary>Gets whether the widget stays above other windows.</summary>
    public bool AlwaysOnTop { get; init; }

    /// <summary>Gets whether the widget appears when a break starts.</summary>
    public bool ShowWidgetOnBreak { get; init; }

    /// <summary>Gets whether the widget is disposed when hidden.</summary>
    public bool LowMemoryMode { get; init; }

    /// <summary>Gets the selected color theme.</summary>
    public ThemeMode Theme { get; init; }

    /// <summary>Gets the saved widget position.</summary>
    public WindowPlacement Window { get; init; }
}
