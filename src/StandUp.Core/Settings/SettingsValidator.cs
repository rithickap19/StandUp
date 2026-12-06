using System.Buffers;

namespace StandUp.Core.Settings;

/// <summary>Validates user edits and repairs loaded settings.</summary>
public static class SettingsValidator
{
    private static readonly SearchValues<char> InvalidFileNameCharacters = SearchValues.Create("<>:\"/\\|?*");

    /// <summary>Checks settings before saving.</summary>
    public static IReadOnlyList<ValidationError> Validate(AppSettings s)
    {
        var errors = new List<ValidationError>();
        if (s.IntervalMinutes is < 1 or > 480)
        {
            errors.Add(new("intervalMinutes", "Enter a number from 1 to 480."));
        }

        if (s.BreakMinutes is < 1 or > 60)
        {
            errors.Add(new("breakMinutes", "Enter a number from 1 to 60."));
        }
        else if (s.BreakMinutes >= s.IntervalMinutes)
        {
            errors.Add(new("breakMinutes", "Break must be shorter than the interval."));
        }

        if (s.Sound is not { } sound)
        {
            errors.Add(new("sound", "Choose an alert sound."));
        }
        else
        {
            if (sound.Volume is < 0 or > 100)
            {
                errors.Add(new("sound.volume", "Enter a volume from 0 to 100."));
            }

            if (!Enum.IsDefined(sound.Source) ||
                (sound.Source == SoundSource.Custom || sound.CustomFileName is not null) &&
                !IsSoundFileName(sound.CustomFileName))
            {
                errors.Add(new("sound.customFileName", "Choose an .mp3 or .wav file."));
            }
        }

        if (!Enum.IsDefined(s.Theme))
        {
            errors.Add(new("theme", "Choose System, Light, or Dark."));
        }

        return errors;
    }

    /// <summary>Repairs invalid values in loaded settings.</summary>
    public static AppSettings Sanitize(AppSettings s)
    {
        var interval = Math.Clamp(s.IntervalMinutes, 2, 480);
        var sound = s.Sound ?? new SoundSettings();
        var validFile = IsSoundFileName(sound.CustomFileName);
        return s with
        {
            IntervalMinutes = interval,
            BreakMinutes = Math.Clamp(s.BreakMinutes, 1, Math.Min(60, interval - 1)),
            Sound = sound with
            {
                Volume = Math.Clamp(sound.Volume, 0, 100),
                Source = validFile && sound.Source == SoundSource.Custom ? SoundSource.Custom : SoundSource.Default,
                CustomFileName = validFile ? sound.CustomFileName : null,
            },
            Theme = Enum.IsDefined(s.Theme) ? s.Theme : ThemeMode.System,
            Window = s.Window ?? new WindowPlacement(),
        };
    }

    internal static bool IsSoundFileName(string? name) =>
        !string.IsNullOrWhiteSpace(name) &&
        name.Trim().Length == name.Length &&
        !name.Contains("..", StringComparison.Ordinal) &&
        !name.Any(char.IsControl) &&
        name.AsSpan().IndexOfAny(InvalidFileNameCharacters) < 0 &&
        (name.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase) ||
         name.EndsWith(".wav", StringComparison.OrdinalIgnoreCase));
}
