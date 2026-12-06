using StandUp.App.Platform;
using StandUp.Core.Engine;
using StandUp.Core.Settings;

namespace StandUp.App.Services;

internal sealed class SettingsEditor(
    ISettingsStore store, ITimerEngine engine, AppPaths paths, Autostart startup, AudioPlayer audio, Log log)
{
    internal AppSettings Current
    {
        get
        {
            var settings = store.Current;
            return settings with { StartWithWindows = startup.IsEnabled(settings.StartWithWindows) };
        }
    }

    internal bool Test(AppSettings candidate, string? selectedPath)
    {
        var sound = candidate.Sound;
        var path = selectedPath ?? (sound.Source == SoundSource.Custom && sound.CustomFileName is { } file
            ? Path.Combine(paths.Sounds, file)
            : AlertService.DefaultChimePath);
        return sound.Enabled && audio.TryPlay(path, sound.Volume);
    }

    internal SaveResult Save(AppSettings candidate, string? selectedPath)
    {
        var previous = store.Current;
        candidate = candidate with { Window = previous.Window };
        var errors = SettingsValidator.Validate(candidate);
        if (errors.Count != 0)
        {
            return new(false, previous, errors);
        }

        var startupWasEnabled = startup.IsEnabled(previous.StartWithWindows);
        bool changeStartup = startupWasEnabled != candidate.StartWithWindows;
        if (changeStartup && !startup.TrySetEnabled(candidate.StartWithWindows))
        {
            return Error(previous, "Couldn't change the Windows startup setting.");
        }

        bool success = false;
        string? temporary = null;
        string? destination = null;
        string? backup = null;
        bool replaced = false;
        try
        {
            if (selectedPath is not null && candidate.Sound is { Source: SoundSource.Custom, CustomFileName: { } soundName })
            {
                if (!TryGetSoundName(selectedPath, out var expectedName) || expectedName != soundName)
                {
                    return Error(previous, "Choose an existing .mp3 or .wav file up to 10 MB.");
                }

                audio.Stop();
                Directory.CreateDirectory(paths.Sounds);
                destination = Path.Combine(paths.Sounds, soundName);
                string transaction = Guid.NewGuid().ToString("N");
                temporary = destination + "." + transaction + ".tmp";
                File.Copy(selectedPath, temporary);
                if (new FileInfo(temporary).Length is 0 or > 10 * 1024 * 1024)
                {
                    return Error(previous, "Choose an existing .mp3 or .wav file up to 10 MB.");
                }

                if (File.Exists(destination))
                {
                    backup = destination + "." + transaction + ".bak";
                    File.Replace(temporary, destination, backup);
                }
                else
                {
                    File.Move(temporary, destination);
                }

                replaced = true;
            }

            var result = store.Save(candidate);
            if (!result.Ok)
            {
                return result;
            }

            success = true;
            if (selectedPath is not null && previous.Sound.CustomFileName is "custom-alert.wav" or "custom-alert.mp3" &&
                previous.Sound.CustomFileName != candidate.Sound.CustomFileName)
            {
                Delete(Path.Combine(paths.Sounds, previous.Sound.CustomFileName));
            }

            var length = TimeSpan.FromMinutes(candidate.BreakMinutes);
            if (candidate.IntervalMinutes != previous.IntervalMinutes)
            {
                engine.ApplyTiming(new EngineTiming(TimeSpan.FromMinutes(candidate.IntervalMinutes), length));
            }
            else if (candidate.BreakMinutes != previous.BreakMinutes)
            {
                engine.UpdateBreakLength(length);
            }

            return result;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            log.Warn("Couldn't import the selected sound.", ex);
            return Error(previous, "Couldn't copy the selected sound. Check that the file is readable and try again.");
        }
        finally
        {
            if (!success && changeStartup)
            {
                startup.TrySetEnabled(startupWasEnabled);
            }

            if (!success && replaced && destination is not null)
            {
                RestoreSound(destination, backup);
            }

            Delete(temporary);
            if (success)
            {
                Delete(backup);
            }
        }
    }

    internal static bool TryGetSoundName(string path, out string fileName)
    {
        fileName = string.Empty;
        var extension = Path.GetExtension(path).ToLowerInvariant();
        if (extension is not (".mp3" or ".wav"))
        {
            return false;
        }

        try
        {
            var source = new FileInfo(path);
            if (!source.Exists || source.Length is 0 or > 10 * 1024 * 1024)
            {
                return false;
            }

            fileName = "custom-alert" + extension;
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private void RestoreSound(string destination, string? backup)
    {
        try
        {
            if (backup is null)
            {
                File.Delete(destination);
            }
            else
            {
                File.Move(backup, destination, overwrite: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            log.Warn("Couldn't restore the previous custom sound.", ex);
        }
    }

    private void Delete(string? path)
    {
        if (path is null)
        {
            return;
        }

        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            log.Warn("Couldn't remove a sound file.", ex);
        }
    }

    private static SaveResult Error(AppSettings settings, string message) =>
        new(false, settings, [new ValidationError("settings", message)]);
}
