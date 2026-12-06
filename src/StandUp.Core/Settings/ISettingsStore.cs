namespace StandUp.Core.Settings;

/// <summary>Exposes loaded preferences and persists changes.</summary>
public interface ISettingsStore
{
    /// <summary>Gets the current settings.</summary>
    AppSettings Current { get; }

    /// <summary>Occurs after settings change successfully.</summary>
    event EventHandler<AppSettings> Changed;

    /// <summary>Validates and atomically saves a candidate settings record.</summary>
    SaveResult Save(AppSettings candidate);
}
