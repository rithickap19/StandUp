using System.Text.Json.Serialization;

namespace StandUp.Core.Settings;

/// <summary>Identifies the widget color theme.</summary>
[JsonConverter(typeof(SettingsEnumConverter<ThemeMode>))]
public enum ThemeMode
{
    /// <summary>Follow Windows appearance preferences.</summary>
    System,

    /// <summary>Use the light theme.</summary>
    Light,

    /// <summary>Use the dark theme.</summary>
    Dark,
}
