using System.Text.Json;
using StandUp.Core.Settings;

namespace StandUp.App.Platform;

internal sealed class FileSettingsStore : ISettingsStore
{
    private readonly object gate = new();
    private readonly AppPaths paths;
    private readonly TimeProvider clock;
    private readonly Log log;
    private AppSettings current;

    internal FileSettingsStore(AppPaths paths, TimeProvider clock)
    {
        this.paths = paths;
        this.clock = clock;
        log = new Log(paths.Log, clock);
        current = Load();
    }

    public AppSettings Current
    {
        get
        {
            lock (gate)
            {
                return current;
            }
        }
    }

    internal bool SettingsWereReset { get; private set; }

    public event EventHandler<AppSettings>? Changed;

    public SaveResult Save(AppSettings candidate)
    {
        var errors = SettingsValidator.Validate(candidate);
        lock (gate)
        {
            if (errors.Count != 0)
            {
                return new(false, current, errors);
            }

            if (!TryWrite(candidate))
            {
                return new(false, current, [new("settings", "Couldn't save settings. Check that your user folder is writable, then try again.")]);
            }

            current = candidate;
        }

        Changed?.Invoke(this, candidate);
        return new(true, candidate, []);
    }

    private AppSettings Load()
    {
        try
        {
            using var input = File.OpenRead(paths.Settings);
            var settings = JsonSerializer.Deserialize(input, SettingsJsonContext.Default.AppSettings)
                ?? throw new JsonException("The settings document is null.");
            DeleteSeed();
            return SettingsValidator.Sanitize(settings);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return ImportSeed();
        }
        catch (JsonException ex)
        {
            SettingsWereReset = true;
            log.Warn("Settings were damaged.", ex);
            ArchiveCorruptSettings();
            DeleteSeed();
            return new();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            log.Warn("Couldn't read settings.", ex);
            return new();
        }
    }

    private AppSettings ImportSeed()
    {
        AppSettings settings;
        try
        {
            using var input = File.OpenRead(paths.Seed);
            settings = JsonSerializer.Deserialize(input, SettingsJsonContext.Default.InstallSeed)?.Merge() ?? new();
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return new();
        }
        catch (JsonException ex)
        {
            log.Warn("Installer settings were damaged.", ex);
            settings = new();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            log.Warn("Couldn't read installer settings.", ex);
            return new();
        }

        if (TryWrite(settings))
        {
            DeleteSeed();
        }

        return settings;
    }

    private bool TryWrite(AppSettings settings)
    {
        var temporary = paths.Settings + ".tmp";
        try
        {
            Directory.CreateDirectory(paths.DataDir);
            using (var output = File.Create(temporary))
            {
                JsonSerializer.Serialize(output, settings, SettingsJsonContext.Default.AppSettings);
                output.Flush(flushToDisk: true);
            }

            if (File.Exists(paths.Settings))
            {
                File.Replace(temporary, paths.Settings, destinationBackupFileName: null);
            }
            else
            {
                File.Move(temporary, paths.Settings);
            }

            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            log.Warn("Couldn't save settings.", ex);
            return false;
        }
    }

    private void DeleteSeed()
    {
        try
        {
            File.Delete(paths.Seed);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            log.Warn("Couldn't remove installer settings.", ex);
        }
    }

    private void ArchiveCorruptSettings()
    {
        try
        {
            var stamp = clock.GetUtcNow().ToString("yyyyMMddHHmmssfffffff", System.Globalization.CultureInfo.InvariantCulture);
            File.Move(paths.Settings, Path.Combine(paths.DataDir, $"settings.corrupt-{stamp}-{Guid.NewGuid():N}.json"));
            var backups = Directory.EnumerateFiles(paths.DataDir, "settings.corrupt-*.json")
                .OrderDescending(StringComparer.Ordinal);
            foreach (var backup in backups.Skip(3))
            {
                File.Delete(backup);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            log.Warn("Couldn't archive corrupt settings.", ex);
        }
    }
}
