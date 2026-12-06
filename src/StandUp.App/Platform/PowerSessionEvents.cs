using Microsoft.Win32;
using StandUp.Core.Engine;

namespace StandUp.App.Platform;

internal sealed class PowerSessionEvents : IDisposable
{
    private readonly Lock gate = new();
    private readonly ITimerEngine engine;
    private readonly TimeProvider clock;
    private long? awaySince;
    private bool locked;
    private bool suspended;

    internal event EventHandler? Returned;

    internal bool IsAway
    {
        get
        {
            lock (gate)
            {
                return awaySince.HasValue;
            }
        }
    }

    internal PowerSessionEvents(ITimerEngine engine, TimeProvider clock)
    {
        this.engine = engine;
        this.clock = clock;
        SystemEvents.PowerModeChanged += OnPower;
        SystemEvents.SessionSwitch += OnSession;
        SystemEvents.TimeChanged += OnTimeChanged;
    }

    public void Dispose()
    {
        SystemEvents.PowerModeChanged -= OnPower;
        SystemEvents.SessionSwitch -= OnSession;
        SystemEvents.TimeChanged -= OnTimeChanged;
    }

    private void OnPower(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode is PowerModes.Suspend or PowerModes.Resume)
        {
            RecordPresence(isLock: false, away: e.Mode == PowerModes.Suspend);
        }
    }

    private void OnSession(object sender, SessionSwitchEventArgs e)
    {
        if (e.Reason is SessionSwitchReason.SessionLock or SessionSwitchReason.SessionUnlock)
        {
            RecordPresence(isLock: true, away: e.Reason == SessionSwitchReason.SessionLock);
        }
    }

    private void OnTimeChanged(object? sender, EventArgs e)
    {
        lock (gate)
        {
            if (awaySince is null)
            {
                engine.NotifySystemResumed();
            }
        }
    }

    private void RecordPresence(bool isLock, bool away)
    {
        bool returned = false;
        lock (gate)
        {
            if (isLock)
            {
                locked = away;
            }
            else
            {
                suspended = away;
            }

            if (locked || suspended)
            {
                awaySince ??= clock.GetTimestamp();
                return;
            }

            if (awaySince is { } start)
            {
                awaySince = null;
                engine.NotifyAway(clock.GetElapsedTime(start));
                returned = true;
            }
            else
            {
                engine.NotifySystemResumed();
            }
        }

        if (returned)
        {
            Returned?.Invoke(this, EventArgs.Empty);
        }
    }
}
