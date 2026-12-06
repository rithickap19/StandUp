namespace StandUp.App.Ui;

internal static class Glyphs
{
    internal static string Pause(bool glyphFont, bool paused) => (glyphFont, paused) switch
    {
        (true, false) => "\uE769",
        (true, true) => "\uE768",
        (false, false) => "⏸",
        _ => "▶",
    };

    internal static string Skip(bool glyphFont) => glyphFont ? "\uE893" : "⏭";
    internal static string Settings(bool glyphFont) => glyphFont ? "\uE713" : "⚙";
    internal static string Minimize(bool glyphFont) => glyphFont ? "\uE921" : "–";
}
