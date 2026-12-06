using Microsoft.Extensions.Time.Testing;
using StandUp.App.Platform;
using StandUp.App.Services;
using StandUp.App.Ui;
using StandUp.Core.Engine;
using Xunit;

namespace StandUp.App.Tests;

[Collection("Windows forms")]
public sealed class BreakOverlayTests
{
    [Fact]
    public async Task EveryMonitorShowsTheSameBreakAndBothButtonsWork()
    {
        var result = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                VerifyOverlays();
                result.SetResult();
            }
            catch (Exception exception)
            {
                result.SetException(exception);
            }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        await result.Task.WaitAsync(TimeSpan.FromSeconds(15));
    }

    private static void VerifyOverlays()
    {
        var clock = new FakeTimeProvider();
        var paths = new AppPaths(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));
        var log = new Log(paths.Log, clock);
        var store = new FileSettingsStore(paths, clock);
        using var ui = new WindowsFormsSynchronizationContext();
        using var audio = new AudioPlayer(clock, log, ui);
        var duration = TimeSpan.FromMinutes(5);
        using var engine = new TimerEngine(clock, new EngineTiming(TimeSpan.FromHours(1), duration));
        var editor = new SettingsEditor(store, engine, paths, new Autostart(log), audio, log);
        using var windows = new WindowCoordinator(engine, store, editor, clock, log, ui);
        engine.SnapshotChanged += (_, snapshot) => windows.Render(snapshot);
        engine.Start();
        engine.StartBreakNow();
        var muteRequests = 0;
        windows.ShowBreakOverlay(() => muteRequests++);

        var overlays = Application.OpenForms.OfType<BreakOverlayForm>().ToArray();
        Assert.Equal(Screen.AllScreens.Length, overlays.Length);
        foreach (var screen in Screen.AllScreens)
        {
            Assert.Contains(overlays, overlay => overlay.Bounds == screen.Bounds && overlay.TopMost);
        }

        Options(overlays[0]).Single(button => button.Text == "Add 2 minutes").PerformClick();
        Assert.Equal(duration + TimeSpan.FromMinutes(2), engine.Snapshot.Remaining);
        Assert.All(overlays, overlay => Assert.Contains(
            overlay.Controls[0].Controls.OfType<Label>(), label => label.Text == "7:00"));

        Options(overlays[0]).Single(button => button.Text == "Mute sound").PerformClick();
        Assert.Equal(1, muteRequests);
        Assert.All(overlays, overlay =>
            Assert.False(Options(overlay).Single(button => button.Text == "Sound muted").Enabled));
        Assert.Equal(Phase.Break, engine.Snapshot.Phase);
        Assert.Equal(duration + TimeSpan.FromMinutes(2), engine.Snapshot.Remaining);

        Options(overlays[^1]).Single(button => button.Text == "Skip break").PerformClick();
        Assert.Equal(Phase.Working, engine.Snapshot.Phase);
        Assert.All(overlays, overlay => Assert.True(overlay.IsDisposed));

        engine.StartBreakNow();
        windows.ShowBreakOverlay(() => muteRequests++);
        overlays = Application.OpenForms.OfType<BreakOverlayForm>().ToArray();
        Assert.All(overlays, overlay =>
            Assert.True(Options(overlay).Single(button => button.Text == "Mute sound").Enabled));
        clock.Advance(duration);
        Assert.Equal(Phase.Working, engine.Snapshot.Phase);
        Assert.All(overlays, overlay => Assert.True(overlay.IsDisposed));
    }

    private static IEnumerable<Button> Options(Form overlay) =>
        overlay.Controls[0].Controls.OfType<FlowLayoutPanel>().Single().Controls.OfType<Button>();
}
