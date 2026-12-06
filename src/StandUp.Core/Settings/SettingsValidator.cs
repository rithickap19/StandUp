namespace StandUp.Core.Settings;

/// <summary>Validates user edits and repairs loaded settings.</summary>
public static class SettingsValidator
{
    /// <summary>Checks settings before saving.</summary>
    public static IReadOnlyList<ValidationError> Validate(AppSettings s) =>
        throw new NotImplementedException("Settings validation is tracked in issue #3.");

    /// <summary>Repairs invalid values in loaded settings.</summary>
    public static AppSettings Sanitize(AppSettings s) =>
        throw new NotImplementedException("Settings sanitization is tracked in issue #3.");
}
