using StandUp.App.Platform;
using StandUp.App.Services;
using StandUp.Core.Engine;

namespace StandUp.App;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        var paths = AppPaths.ForCurrentUser();
#if DEBUG
        if (Array.Exists(args, arg => string.Equals(arg, "--demo", StringComparison.Ordinal)))
        {
            Ui.WidgetDemo.Run(paths);
            return;
        }
#endif
        using var instance = SingleInstance.TryAcquire();
        if (instance is null)
        {
            return;
        }

        var clock = TimeProvider.System;
        var log = new Log(paths.Log, clock);
        var store = new FileSettingsStore(paths, clock);
        var settings = store.Current;
        using var engine = new TimerEngine(clock, new EngineTiming(
            TimeSpan.FromMinutes(settings.IntervalMinutes), TimeSpan.FromMinutes(settings.BreakMinutes)));
        using var ui = new WindowsFormsSynchronizationContext();
        using var audio = new AudioPlayer(clock, log, ui);
        var editor = new SettingsEditor(store, engine, paths, new Autostart(log), audio, log);
        using var windows = new WindowCoordinator(engine, store, editor, clock, log, ui);
        using var context = new TrayApplicationContext(instance, windows, engine, ui, clock);
        using var power = new PowerSessionEvents(engine, clock);
        using var alerts = new AlertService(engine, store, windows, context, power, audio, paths, clock, ui);
        engine.Start();

        if (!Array.Exists(args, arg => string.Equals(arg, "--autostart", StringComparison.OrdinalIgnoreCase)) ||
            !settings.StartMinimizedOnLogin)
        {
            windows.ShowWidget(activate: true);
        }

        if (store.SettingsWereReset)
        {
            context.ShowNotification("Settings reset", "Settings were damaged and have been reset to defaults.", ToolTipIcon.Warning);
        }

        Application.Run(context);
    }
}
