using StandUp.App.Platform;

namespace StandUp.App;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        var settings = new FileSettingsStore(AppPaths.ForCurrentUser(), TimeProvider.System);
        using var context = new TrayApplicationContext(settings.SettingsWereReset);
        Application.Run(context);
    }
}
