using System.Diagnostics;

namespace StandUp.App.Platform;

internal sealed class Log(string path, TimeProvider clock)
{
    private const int MaxBytes = 256 * 1024;
    private readonly object gate = new();

    internal void Warn(string message, Exception exception)
    {
        lock (gate)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                var file = new FileInfo(path);
                if (file.Exists && file.Length >= MaxBytes)
                {
                    File.Move(path, path + ".1", overwrite: true);
                }

                File.AppendAllText(path, FormattableString.Invariant(
                    $"{clock.GetUtcNow():O} WARN {message} ({exception.GetType().Name}){Environment.NewLine}"));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Debug.WriteLine(ex.Message);
            }
        }
    }
}
