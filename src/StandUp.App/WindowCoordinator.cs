using StandUp.App.Platform;
using StandUp.App.Services;
using StandUp.App.Ui;
using StandUp.Core.Engine;
using StandUp.Core.Settings;

namespace StandUp.App;

internal sealed class WindowCoordinator(
    ITimerEngine engine, ISettingsStore store, SettingsEditor editor, TimeProvider clock, Log log,
    SynchronizationContext ui) : IDisposable
{
    private readonly MemoryTrimmer trimmer = new(clock);
    private WidgetForm? widget;
    private Point? lastPosition;
    private BreakOverlaySession? overlay;
    private bool restoreWidget;

    internal bool IsVisible => widget?.Visible == true;

    internal event EventHandler? VisibilityChanged;

    internal void ShowWidget(bool activate)
    {
        if (overlay is not null)
        {
            if (activate)
            {
                overlay.Activate();
            }

            return;
        }

        trimmer.Cancel();
        if (widget is null)
        {
            var settings = store.Current;
            widget = new WidgetForm(engine.Snapshot, settings, clock, log);
            widget.PauseRequested += OnPause;
            widget.SkipRequested += OnSkip;
            widget.SettingsRequested += OnSettings;
            widget.HideRequested += OnHide;
            var saved = settings.Window;
            var position = lastPosition ?? (saved.X is { } x && saved.Y is { } y ? new Point(x, y) : null);
            widget.Location = FitWidget(widget.Size, position);
        }

        widget.WindowState = FormWindowState.Normal;
        widget.TopMost = store.Current.AlwaysOnTop;
        widget.Render(engine.Snapshot);
        if (!widget.Visible)
        {
            widget.Show();
            widget.Location = FitWidget(widget.Size, widget.Location);
            VisibilityChanged?.Invoke(this, EventArgs.Empty);
        }

        if (activate)
        {
            widget.Activate();
        }
    }

    internal void HideWidget()
    {
        if (widget is not { Visible: true })
        {
            return;
        }

        SavePosition();
        if (store.Current.LowMemoryMode)
        {
            DisposeWidget();
            trimmer.TrimSoon();
        }
        else
        {
            widget.CloseSettings(store.Current);
            widget.Hide();
        }

        VisibilityChanged?.Invoke(this, EventArgs.Empty);
    }

    internal void Render(TimerSnapshot snapshot)
    {
        if (overlay is not null)
        {
            if (snapshot.Phase == Phase.Break)
            {
                overlay.Render(snapshot);
                return;
            }

            overlay.Dispose();
            overlay = null;
            if (restoreWidget)
            {
                ShowWidget(activate: false);
            }
            else if (store.Current.LowMemoryMode)
            {
                trimmer.TrimSoon();
            }

            restoreWidget = false;
        }

        if (widget is not null)
        {
            widget.TopMost = store.Current.AlwaysOnTop;
            widget.Render(snapshot);
        }
    }

    internal void ShowBreakOverlay(Action muteSound)
    {
        if (overlay is not null || engine.Snapshot.Phase != Phase.Break)
        {
            return;
        }

        restoreWidget = IsVisible;
        HideWidget();
        trimmer.Cancel();
        overlay = new BreakOverlaySession(engine, clock, ui, Theme.Resolve(store.Current.Theme, log), muteSound);
    }

    internal void ShowNotice(string text) => widget?.ShowNotice(text);

    internal void OpenSettings()
    {
        ShowWidget(activate: true);
        if (overlay is not null || widget is not { IsEditingSettings: false } form)
        {
            return;
        }

        var panel = new SettingsPanel(editor);
        panel.ThemePreview += form.ApplyTheme;
        panel.CloseRequested += (_, _) => ClosePanel(form);
        panel.IntervalChanged += (_, _) =>
        {
            ClosePanel(form);
            form.ShowNotice("Timer restarted", TimeSpan.FromSeconds(3));
        };
        form.ShowSettings(panel);
        form.Location = FitWidget(form.Size, form.Location);
    }

    private void ClosePanel(WidgetForm form)
    {
        var preferences = store.Current;
        form.CloseSettings(preferences);
        form.TopMost = preferences.AlwaysOnTop;
    }

    public void Dispose()
    {
        overlay?.Dispose();
        overlay = null;
        SavePosition();
        DisposeWidget();
        trimmer.Dispose();
    }

    private void DisposeWidget()
    {
        if (widget is not { } form)
        {
            return;
        }

        widget = null;
        form.PauseRequested -= OnPause;
        form.SkipRequested -= OnSkip;
        form.SettingsRequested -= OnSettings;
        form.HideRequested -= OnHide;
        form.Dispose();
    }

    private void SavePosition()
    {
        if (widget is not { Visible: true })
        {
            return;
        }

        var current = store.Current;
        var position = widget.Location;
        lastPosition = position;
        if (current.Window.X != position.X || current.Window.Y != position.Y)
        {
            store.Save(current with { Window = new WindowPlacement { X = position.X, Y = position.Y } });
        }
    }

    private static Point FitWidget(Size size, Point? desired)
    {
        if (desired is { } point)
        {
            var area = Screen.FromRectangle(new Rectangle(point, size)).WorkingArea;
            if (area.IntersectsWith(new Rectangle(point, size)))
            {
                return new(Math.Clamp(point.X, area.Left, Math.Max(area.Left, area.Right - size.Width)),
                    Math.Clamp(point.Y, area.Top, Math.Max(area.Top, area.Bottom - size.Height)));
            }
        }

        var primary = Screen.PrimaryScreen?.WorkingArea ?? Screen.FromPoint(Point.Empty).WorkingArea;
        return new(Math.Max(primary.Left, primary.Right - size.Width - 16),
            Math.Max(primary.Top, primary.Bottom - size.Height - 16));
    }

    private void OnPause(object? sender, EventArgs e) => engine.TogglePause();

    private void OnSkip(object? sender, EventArgs e) => engine.SkipBreak();

    private void OnSettings(object? sender, EventArgs e) => OpenSettings();

    private void OnHide(object? sender, EventArgs e) => widget?.BeginInvoke(new Action(HideWidget));
}
