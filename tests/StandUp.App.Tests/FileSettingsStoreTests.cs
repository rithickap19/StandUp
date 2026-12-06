using StandUp.App.Platform;
using StandUp.Core.Settings;
using Xunit;

namespace StandUp.App.Tests;

public sealed class FileSettingsStoreTests : IDisposable
{
    private readonly AppPaths paths = new(Directory.CreateTempSubdirectory("StandUp-tests-").FullName);

    [Fact]
    public void MissingFilesReturnDefaultsWithoutWritingSettings()
    {
        var store = Open();

        Assert.Equal(new AppSettings(), store.Current);
        Assert.False(File.Exists(paths.Settings));
    }

    [Fact]
    public void ImportsInstallerChoicesAndKeepsExistingSettingsOnUpgrade()
    {
        File.WriteAllText(paths.Seed, """{"schemaVersion":1,"intervalMinutes":45,"breakMinutes":10,"soundFile":"custom-alert.mp3","startWithWindows":false}""");
        var store = Open();

        Assert.Equal(45, store.Current.IntervalMinutes);
        Assert.Equal(10, store.Current.BreakMinutes);
        Assert.Equal("custom-alert.mp3", store.Current.Sound.CustomFileName);
        Assert.False(store.Current.StartWithWindows);
        Assert.True(File.Exists(paths.Settings));
        Assert.False(File.Exists(paths.Seed));

        File.WriteAllText(paths.Seed, """{"intervalMinutes":30}""");

        Assert.Equal(store.Current, Open().Current);
        Assert.False(File.Exists(paths.Seed));
    }

    [Theory]
    [InlineData("999")]
    [InlineData("\"invalid\"")]
    public void BadSeedIntervalDefaultsIndependently(string interval)
    {
        File.WriteAllText(paths.Seed, $$"""{"intervalMinutes":{{interval}},"breakMinutes":10,"soundFile":"custom-alert.wav","startWithWindows":false}""");

        var settings = Open().Current;

        Assert.Equal(60, settings.IntervalMinutes);
        Assert.Equal(10, settings.BreakMinutes);
        Assert.Equal(SoundSource.Custom, settings.Sound.Source);
        Assert.False(settings.StartWithWindows);
        Assert.False(File.Exists(paths.Seed));
    }

    [Fact]
    public void CorruptFilesAreArchivedWithOnlyThreeBackups()
    {
        for (var i = 0; i < 4; i++)
        {
            File.WriteAllText(paths.Settings, "{broken");
            var store = Open();
            Assert.True(store.SettingsWereReset);
            Assert.Equal(new AppSettings(), store.Current);
            Assert.False(File.Exists(paths.Settings));
        }

        Assert.Equal(3, Directory.GetFiles(paths.DataDir, "settings.corrupt-*.json").Length);
        Assert.True(File.Exists(paths.Log));
    }

    [Fact]
    public void InterruptedWriteLeavesOriginalAndSuccessfulRetryPublishesChange()
    {
        var store = Open();
        Assert.True(store.Save(new AppSettings { IntervalMinutes = 30 }).Ok);
        var temporary = paths.Settings + ".tmp";
        File.WriteAllText(temporary, "{unfinished");
        Assert.Equal(30, Open().Current.IntervalMinutes);
        var candidate = new AppSettings { IntervalMinutes = 45 };
        var changes = new List<AppSettings>();
        store.Changed += (_, settings) => changes.Add(settings);

        File.Delete(temporary);
        Directory.CreateDirectory(temporary);
        Assert.False(store.Save(candidate).Ok);
        Assert.Equal(30, store.Current.IntervalMinutes);
        Assert.Empty(changes);
        Directory.Delete(temporary);

        Assert.True(store.Save(candidate).Ok);
        Assert.Equal(candidate, Assert.Single(changes));
        Assert.Equal(candidate, Open().Current);
        Assert.False(File.Exists(temporary));
    }

    private FileSettingsStore Open() => new(paths, TimeProvider.System);

    public void Dispose() => Directory.Delete(paths.DataDir, recursive: true);
}
