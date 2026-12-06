namespace StandUp.Core.Engine;

/// <summary>Identifies the active timer phase.</summary>
public enum Phase
{
    /// <summary>The countdown to the next break.</summary>
    Working,

    /// <summary>The countdown to the end of the break.</summary>
    Break,
}
