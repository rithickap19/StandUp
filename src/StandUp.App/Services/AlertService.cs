using StandUp.App.Platform;
using StandUp.Core.Engine;
using StandUp.Core.Settings;

namespace StandUp.App.Services;

internal sealed class AlertService : IDisposable
{
    private static readonly TimeSpan EndAlertWindow = TimeSpan.FromSeconds(10);
    private readonly ITimerEngine engine;
    private readonly ISettingsStore store;
    private readonly WindowCoordinator windows;
    private readonly TrayApplicationContext tray;
    private readonly PowerSessionEvents power;
    private readonly AudioPlayer audio;
    private readonly AppPaths paths;
    private readonly TimeProvider clock;
    private readonly SynchronizationContext ui;
    private bool deferredStart;
    private bool fallbackNoticeShown;
    private bool playingBreakSound;
    private bool breakMuted;
    private bool disposed;

    internal AlertService(ITimerEngine engine, ISettingsStore store, WindowCoordinator windows,
        TrayApplicationContext tray, PowerSessionEvents power, AudioPlayer audio, AppPaths paths,
        TimeProvider clock, SynchronizationContext ui)
    {
        this.engine = engine;
        this.store = store;
        this.windows = windows;
        this.tray = tray;
        this.power = power;
        this.audio = audio;
        this.paths = paths;
        this.clock = clock;
        this.ui = ui;
        engine.BreakStarted += OnBreakStarted;
        engine.BreakEnded += OnBreakEnded;
        engine.SnapshotChanged += OnSnapshotChanged;
        power.Returned += OnReturned;
    }

    internal static string DefaultChimePath => Path.Combine(AppContext.BaseDirectory, "default-chime.wav");

    public void Dispose()
    {
        disposed = true;
        engine.BreakStarted -= OnBreakStarted;
        engine.BreakEnded -= OnBreakEnded;
        engine.SnapshotChanged -= OnSnapshotChanged;
        power.Returned -= OnReturned;
    }

    private void OnBreakStarted(object? sender, BreakEventArgs e) => ui.Post(_ => DeliverStart(), null);

    private void OnSnapshotChanged(object? sender, TimerSnapshot snapshot)
    {
        if (snapshot.Phase == Phase.Working)
        {
            ui.Post(_ =>
            {
                if (!disposed)
                {
                    StopBreakSound();
                }
            }, null);
        }
    }

    private void OnBreakEnded(object? sender, BreakEventArgs e)
    {
        if (e.Lateness <= EndAlertWindow && !power.IsAway)
        {
            var dueAt = clock.GetUtcNow() - e.Lateness;
            ui.Post(_ => DeliverEnd(dueAt), null);
        }
    }

    private void OnReturned(object? sender, EventArgs e) => ui.Post(_ =>
    {
        if (!disposed && deferredStart)
        {
            deferredStart = false;
            DeliverStart();
        }
    }, null);

    private void DeliverStart()
    {
        if (disposed || engine.Snapshot is not { Phase: Phase.Break } snapshot)
        {
            return;
        }

        if (power.IsAway)
        {
            deferredStart = true;
            return;
        }

        deferredStart = false;
        breakMuted = false;
        var settings = store.Current;
        if (settings.ShowWidgetOnBreak)
        {
            windows.ShowBreakOverlay(MuteBreakSound);
        }

        tray.ShowNotification("Time to stand up",
            FormattableString.Invariant($"Take a {snapshot.PhaseLength.TotalMinutes:0}-minute break. Stretch, walk, rest your eyes."));
        var sound = settings.Sound;
        if (sound.Enabled && sound.Volume > 0)
        {
            if (sound.Source == SoundSource.Custom && sound.CustomFileName is { } fileName)
            {
                playingBreakSound = audio.TryPlay(Path.Combine(paths.Sounds, fileName), sound.Volume);
                if (!playingBreakSound)
                {
                    playingBreakSound = audio.TryPlay(DefaultChimePath, sound.Volume);
                    if (playingBreakSound && !fallbackNoticeShown)
                    {
                        fallbackNoticeShown = true;
                        windows.ShowNotice("Sound file missing — using default");
                        tray.ShowNotification("Sound unavailable", "Using the default chime instead.", ToolTipIcon.Warning);
                    }
                }
            }
            else
            {
                playingBreakSound = audio.TryPlay(DefaultChimePath, sound.Volume);
            }
        }
    }

    private void MuteBreakSound()
    {
        breakMuted = true;
        StopBreakSound();
    }

    private void StopBreakSound()
    {
        if (playingBreakSound)
        {
            playingBreakSound = false;
            audio.Stop();
        }
    }

    private void DeliverEnd(DateTimeOffset dueAt)
    {
        if (disposed || power.IsAway || clock.GetUtcNow() - dueAt > EndAlertWindow ||
            engine.Snapshot.Phase != Phase.Working)
        {
            return;
        }

        deferredStart = false;
        var settings = store.Current;
        tray.ShowNotification("Break over",
            FormattableString.Invariant($"Back to it. Next break in {settings.IntervalMinutes} minutes."));
        if (!breakMuted && settings.Sound.Enabled && settings.Sound.Volume > 0)
        {
            audio.TryPlay(DefaultChimePath, Math.Max(1, settings.Sound.Volume / 3));
        }
    }
}
