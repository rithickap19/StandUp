using System.Text.Json.Serialization;

namespace StandUp.Core.Settings;

/// <summary>Identifies the selected alert sound.</summary>
[JsonConverter(typeof(SettingsEnumConverter<SoundSource>))]
public enum SoundSource
{
    /// <summary>The bundled chime.</summary>
    Default,

    /// <summary>A user-provided sound.</summary>
    Custom,
}
