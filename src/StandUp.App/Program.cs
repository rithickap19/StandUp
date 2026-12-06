using StandUp.App.Platform;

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
        var settings = new FileSettingsStore(paths, TimeProvider.System);
        using var context = new TrayApplicationContext(settings.SettingsWereReset);
        Application.Run(context);
    }
}
