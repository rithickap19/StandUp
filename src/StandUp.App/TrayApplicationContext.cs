using StandUp.App.Platform;
using StandUp.Core.Engine;

namespace StandUp.App;

internal sealed class TrayApplicationContext : ApplicationContext
{
    private readonly ContextMenuStrip menu = new();
    private readonly NotifyIcon icon;
    private readonly SingleInstance instance;
    private readonly WindowCoordinator windows;
    private readonly ITimerEngine engine;
    private readonly SynchronizationContext ui;
    private readonly TimeProvider clock;
    private readonly ToolStripMenuItem visibility;
    private readonly ToolStripMenuItem pause;
    private readonly ToolStripMenuItem start;
    private readonly ToolStripMenuItem skip;
    private readonly Icon workingIcon = LoadIcon("working");
    private readonly Icon breakIcon = LoadIcon("break");
    private readonly Icon pausedIcon = LoadIcon("paused");
    private readonly SendOrPostCallback refresh;
    private long? lastToggle;
    private long? lastTooltip;
    private bool disposed;

    internal TrayApplicationContext(SingleInstance instance, WindowCoordinator windows,
        ITimerEngine engine, SynchronizationContext ui, TimeProvider clock)
    {
        this.instance = instance;
        this.windows = windows;
        this.engine = engine;
        this.ui = ui;
        this.clock = clock;
        refresh = RefreshFromEngine;

        visibility = Add("Show widget", ToggleWidget);
        pause = Add("Pause", engine.TogglePause);
        start = Add("Start break now", engine.StartBreakNow);
        skip = Add("Skip break", engine.SkipBreak);
        Add("Restart timer", engine.Restart);
        Add("Settings…", windows.OpenSettings);
        menu.Items.Add(new ToolStripSeparator());
        Add("Quit StandUp", ExitThread);
        menu.Opening += (_, _) => RefreshFromEngine(null);
        icon = new NotifyIcon
        {
            Icon = workingIcon,
            Text = Application.ProductName,
            ContextMenuStrip = menu,
            Visible = true,
        };
        icon.MouseClick += OnClick;
        icon.MouseDoubleClick += OnDoubleClick;
        icon.MouseMove += OnMouseMove;
        icon.BalloonTipClicked += ShowWidget;
        windows.VisibilityChanged += OnVisibilityChanged;
        engine.SnapshotChanged += OnSnapshotChanged;
        instance.ShowRequested += ShowWidget;
        instance.InstallerCloseRequested += OnInstallerClose;
    }

    internal void ShowNotification(string title, string body, ToolTipIcon type = ToolTipIcon.Info) =>
        icon.ShowBalloonTip(8000, title, body, type);

    protected override void Dispose(bool disposing)
    {
        if (disposing && !disposed)
        {
            disposed = true;
            instance.ShowRequested -= ShowWidget;
            instance.InstallerCloseRequested -= OnInstallerClose;
            engine.SnapshotChanged -= OnSnapshotChanged;
            windows.VisibilityChanged -= OnVisibilityChanged;
            icon.Visible = false;
            icon.Dispose();
            menu.Dispose();
            workingIcon.Dispose();
            breakIcon.Dispose();
            pausedIcon.Dispose();
        }

        base.Dispose(disposing);
    }

    private void RefreshFromEngine(object? state)
    {
        if (disposed)
        {
            return;
        }

        var snapshot = engine.Snapshot;
        windows.Render(snapshot);
        pause.Text = snapshot.IsPaused ? "Resume" : "Pause";
        start.Enabled = snapshot.Phase == Phase.Working && !snapshot.IsPaused;
        skip.Enabled = snapshot.Phase == Phase.Break;
        icon.Icon = snapshot.IsPaused ? pausedIcon : snapshot.Phase == Phase.Break ? breakIcon : workingIcon;
        UpdateTooltip(snapshot);
    }

    private void UpdateTooltip(TimerSnapshot snapshot)
    {
        int minutes = (int)Math.Ceiling(snapshot.Remaining.TotalMinutes);
        string status = snapshot.IsPaused ? "Paused" : snapshot.Phase == Phase.Break
            ? FormattableString.Invariant($"On break, {minutes} min left")
            : FormattableString.Invariant($"{minutes} min until break");
        icon.Text = $"{Application.ProductName} — {status}";
        lastTooltip = clock.GetTimestamp();
    }

    private void OnClick(object? sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left &&
            (lastToggle is null || clock.GetElapsedTime(lastToggle.Value) >= TimeSpan.FromMilliseconds(250)))
        {
            lastToggle = clock.GetTimestamp();
            ToggleWidget();
        }
    }

    private void OnDoubleClick(object? sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            lastToggle = clock.GetTimestamp();
            windows.ShowWidget(activate: true);
        }
    }

    private void OnMouseMove(object? sender, MouseEventArgs e)
    {
        if (lastTooltip is null || clock.GetElapsedTime(lastTooltip.Value) >= TimeSpan.FromSeconds(5))
        {
            UpdateTooltip(engine.Snapshot);
        }
    }

    private void ShowWidget(object? sender, EventArgs e) => windows.ShowWidget(activate: true);

    private void OnInstallerClose(object? sender, EventArgs e) => ExitThread();

    private void OnVisibilityChanged(object? sender, EventArgs e) =>
        visibility.Text = windows.IsVisible ? "Hide widget" : "Show widget";

    private void OnSnapshotChanged(object? sender, TimerSnapshot snapshot) => ui.Post(refresh, null);

    private void ToggleWidget()
    {
        if (windows.IsVisible)
        {
            windows.HideWidget();
        }
        else
        {
            windows.ShowWidget(activate: true);
        }
    }

    private ToolStripMenuItem Add(string text, Action action) =>
        (ToolStripMenuItem)menu.Items.Add(text, image: null, (_, _) => action());

    private static Icon LoadIcon(string phase)
    {
        using var stream = typeof(TrayApplicationContext).Assembly.GetManifestResourceStream($"tray-{phase}.ico")!;
        using var icon = new Icon(stream);
        return (Icon)icon.Clone();
    }
}
