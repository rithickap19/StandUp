using System.Globalization;

namespace StandUp.App.Platform;

internal sealed class AudioPlayer : IDisposable
{
    private const string Alias = "standup_alert";
    private const int CapMilliseconds = 30_000;
    private readonly Lock gate = new();
    private readonly TimeProvider clock;
    private readonly Log log;
    private readonly SynchronizationContext ui;
    private readonly SendOrPostCallback closeOnUi;
    private readonly ITimer cleanup;
    private bool open;
    private bool disposed;
    private long started;
    private TimeSpan length;

    internal AudioPlayer(TimeProvider clock, Log log, SynchronizationContext ui)
    {
        this.clock = clock;
        this.log = log;
        this.ui = ui;
        closeOnUi = CleanupOnUi;
        cleanup = clock.CreateTimer(OnCleanup, null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    internal bool TryPlay(string path, int volume)
    {
        lock (gate)
        {
            if (disposed)
            {
                return false;
            }

            Close();
            if (volume <= 0)
            {
                return true;
            }

            if (!Send($"open \"{path}\" type mpegvideo alias {Alias}"))
            {
                return false;
            }

            open = true;
            if (!Send("set " + Alias + " time format milliseconds") ||
                !Send(FormattableString.Invariant($"setaudio {Alias} volume to {Math.Clamp(volume, 0, 100) * 10}")))
            {
                Close();
                return false;
            }

            Span<char> response = stackalloc char[32];
            uint status = NativeMethods.MciCommand("status " + Alias + " length", response);
            int end = response.IndexOf('\0');
            if (end < 0)
            {
                end = response.Length;
            }

            if (status != 0 || !int.TryParse(response[..end], CultureInfo.InvariantCulture, out var milliseconds) || milliseconds <= 0)
            {
                Close();
                return false;
            }

            int playMilliseconds = Math.Min(milliseconds, CapMilliseconds);
            if (!Send(FormattableString.Invariant($"play {Alias} from 0 to {playMilliseconds}")))
            {
                Close();
                return false;
            }

            started = clock.GetTimestamp();
            length = TimeSpan.FromMilliseconds(playMilliseconds);
            cleanup.Change(length, Timeout.InfiniteTimeSpan);
            return true;
        }
    }

    internal void Stop()
    {
        lock (gate)
        {
            if (!disposed)
            {
                Close();
            }
        }
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed)
            {
                return;
            }

            Close();
            disposed = true;
        }

        cleanup.Dispose();
    }

    private void OnCleanup(object? state)
    {
        lock (gate)
        {
            if (!disposed)
            {
                ui.Post(closeOnUi, null);
            }
        }
    }

    private void CleanupOnUi(object? state)
    {
        lock (gate)
        {
            if (!open || disposed)
            {
                return;
            }

            var remaining = length - clock.GetElapsedTime(started);
            if (remaining <= TimeSpan.Zero)
            {
                Close();
            }
            else
            {
                cleanup.Change(remaining, Timeout.InfiniteTimeSpan);
            }
        }
    }

    private void Close()
    {
        cleanup.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        if (open)
        {
            Send("close " + Alias);
            open = false;
        }
    }

    private bool Send(string command)
    {
        uint result = NativeMethods.MciCommand(command, Span<char>.Empty);
        if (result != 0)
        {
            log.Warn(FormattableString.Invariant($"Windows audio returned MCI error {result}."),
                new InvalidOperationException("MCI command failed."));
        }

        return result == 0;
    }
}
