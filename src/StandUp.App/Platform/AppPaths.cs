namespace StandUp.App.Platform;

internal sealed class AppPaths(string dataDir)
{
    internal string DataDir { get; } = dataDir;
    internal string Settings => Path.Combine(DataDir, "settings.json");
    internal string Seed => Path.Combine(DataDir, "install-seed.json");
    internal string Sounds => Path.Combine(DataDir, "sounds");
    internal string Log => Path.Combine(DataDir, "logs", "standup.log");

    internal static AppPaths ForCurrentUser() =>
        new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Application.ProductName!));
}
