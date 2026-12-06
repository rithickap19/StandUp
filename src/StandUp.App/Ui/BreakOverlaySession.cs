using Microsoft.Win32;
using StandUp.Core.Engine;
using StandUp.Core.Formatting;

namespace StandUp.App.Ui;

internal sealed class BreakOverlaySession : IDisposable
{
    private readonly ITimerEngine engine;
    private readonly TimeProvider clock;
    private readonly SynchronizationContext ui;
    private readonly Theme theme;
    private readonly Action mute;
    private readonly System.Windows.Forms.Timer repaint = new();
    private readonly List<BreakOverlayForm> forms = [];
    private TimerSnapshot snapshot;
    private bool disposed;
    private bool muted;

    internal BreakOverlaySession(ITimerEngine engine, TimeProvider clock, SynchronizationContext ui, Theme theme, Action mute)
    {
        this.engine = engine;
        this.clock = clock;
        this.ui = ui;
        this.theme = theme;
        this.mute = mute;
        snapshot = engine.Snapshot;
        repaint.Tick += (_, _) => RefreshCountdown();
        Rebuild();
        repaint.Start();
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
    }

    internal void Render(TimerSnapshot next)
    {
        snapshot = next;
        RefreshCountdown();
    }

    internal void Activate()
    {
        var screen = Screen.FromPoint(Cursor.Position);
        var form = forms.Find(candidate => candidate.Bounds == screen.Bounds);
        (form ?? forms.FirstOrDefault())?.Activate();
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        repaint.Dispose();
        DisposeForms();
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e) =>
        ui.Post(_ =>
        {
            if (!disposed)
            {
                Rebuild();
            }
        }, null);

    private void Rebuild()
    {
        DisposeForms();
        foreach (var screen in Screen.AllScreens)
        {
            var form = new BreakOverlayForm(screen.Bounds, theme, engine.SkipBreak, engine.AddTwoMinutesToBreak, MuteSound);
            if (muted)
            {
                form.MarkSoundMuted();
            }
            forms.Add(form);
        }

        RefreshCountdown();
        for (var i = 0; i < forms.Count; i++)
        {
            var form = forms[i];
            var monitor = form.Bounds;
            form.Show();
            form.Bounds = monitor;
        }

        Activate();
    }

    private void MuteSound()
    {
        if (muted)
        {
            return;
        }

        muted = true;
        mute();
        foreach (var form in forms)
        {
            form.MarkSoundMuted();
        }
    }

    private void RefreshCountdown()
    {
        var now = clock.GetUtcNow();
        var remaining = snapshot.EndsAtUtc is { } deadline ? deadline - now : snapshot.Remaining;
        Span<char> display = stackalloc char[16];
        if (TimeFormat.TryFormat(remaining, display, out int written))
        {
            foreach (var form in forms)
            {
                form.SetCountdown(display[..written]);
            }
        }

        repaint.Interval = 1000 - now.Millisecond;
    }

    private void DisposeForms()
    {
        foreach (var form in forms)
        {
            form.Dispose();
        }

        forms.Clear();
    }
}
