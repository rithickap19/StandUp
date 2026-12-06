namespace StandUp.Core.Settings;

/// <summary>Stores the widget position in virtual-screen pixels.</summary>
public sealed record WindowPlacement
{
    /// <summary>Gets the saved horizontal position, if any.</summary>
    public int? X { get; init; }

    /// <summary>Gets the saved vertical position, if any.</summary>
    public int? Y { get; init; }
}
