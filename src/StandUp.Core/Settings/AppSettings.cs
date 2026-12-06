namespace StandUp.Core.Settings;

/// <summary>Stores the application's versioned preferences.</summary>
public sealed record AppSettings
{
    /// <summary>Gets the persisted schema version.</summary>
    public int SchemaVersion { get; init; } = 1;

    /// <summary>Gets the work interval in minutes.</summary>
    public int IntervalMinutes { get; init; } = 60;

    /// <summary>Gets the break length in minutes.</summary>
    public int BreakMinutes { get; init; } = 5;

    /// <summary>Gets the alert sound preferences.</summary>
    public SoundSettings Sound { get; init; } = new();

    /// <summary>Gets whether to launch at Windows sign-in.</summary>
    public bool StartWithWindows { get; init; } = true;

    /// <summary>Gets whether sign-in launches start in the tray.</summary>
    public bool StartMinimizedOnLogin { get; init; } = true;

    /// <summary>Gets whether the widget stays above other windows.</summary>
    public bool AlwaysOnTop { get; init; } = true;

    /// <summary>Gets whether the widget appears when a break starts.</summary>
    public bool ShowWidgetOnBreak { get; init; } = true;

    /// <summary>Gets whether the widget is disposed when hidden.</summary>
    public bool LowMemoryMode { get; init; } = true;

    /// <summary>Gets the selected color theme.</summary>
    public ThemeMode Theme { get; init; } = ThemeMode.System;

    /// <summary>Gets the saved widget position.</summary>
    public WindowPlacement Window { get; init; } = new();
}
