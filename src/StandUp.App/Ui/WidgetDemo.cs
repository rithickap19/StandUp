#if DEBUG
using StandUp.App.Platform;
using StandUp.Core.Engine;
using StandUp.Core.Settings;

namespace StandUp.App.Ui;

internal static class WidgetDemo
{
    internal static void Run(AppPaths paths)
    {
        var clock = TimeProvider.System;
        TimerSnapshot snapshot = Create(Phase.Working, false, clock);
        using var widget = new WidgetForm(snapshot, new AppSettings(), clock, new Log(paths.Log, clock))
        {
            StartPosition = FormStartPosition.CenterScreen,
            KeyPreview = true,
        };

        void SetPhase(Phase phase, bool paused)
        {
            snapshot = Create(phase, paused, clock);
            widget.Render(snapshot);
        }

        widget.Shown += (_, _) => widget.Activate();
        widget.PauseRequested += (_, _) =>
        {
            var now = clock.GetUtcNow();
            snapshot = snapshot.IsPaused
                ? snapshot with { IsPaused = false, EndsAtUtc = now + snapshot.Remaining }
                : snapshot with { IsPaused = true, Remaining = snapshot.EndsAtUtc!.Value - now, EndsAtUtc = null };
            widget.Render(snapshot);
        };
        widget.SkipRequested += (_, _) => SetPhase(Phase.Working, false);
        widget.SettingsRequested += (_, _) => widget.ShowNotice("Settings panel is scheduled for M6.");
        widget.HideRequested += (_, _) => widget.BeginInvoke(new Action(Application.ExitThread));
        widget.KeyDown += (_, e) =>
        {
            switch (e.KeyCode)
            {
                case Keys.D1: SetPhase(Phase.Working, false); break;
                case Keys.D2: SetPhase(Phase.Working, true); break;
                case Keys.D3: SetPhase(Phase.Break, false); break;
                case Keys.D4: SetPhase(Phase.Break, true); break;
                case Keys.D5: widget.ShowNotice("Sound file missing — using default"); break;
                case Keys.L: widget.ApplyTheme(ThemeMode.Light); break;
                case Keys.D: widget.ApplyTheme(ThemeMode.Dark); break;
                case Keys.S: widget.ApplyTheme(ThemeMode.System); break;
                case Keys.Escape: Application.ExitThread(); break;
                default: return;
            }

            e.Handled = true;
        };

        Application.Run(widget);
    }

    private static TimerSnapshot Create(Phase phase, bool paused, TimeProvider clock)
    {
        var length = phase == Phase.Working ? TimeSpan.FromHours(8) : TimeSpan.FromMinutes(5);
        var remaining = phase == Phase.Working ? length : TimeSpan.FromMinutes(4);
        return new(phase, paused, paused ? null : clock.GetUtcNow() + remaining, remaining, length, 0);
    }
}
#endif
