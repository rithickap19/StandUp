namespace StandUp.Core.Engine;

/// <summary>Describes the current phase and countdown.</summary>
/// <param name="Phase">The current phase.</param>
/// <param name="IsPaused">Whether the countdown is paused.</param>
/// <param name="EndsAtUtc">The deadline when running, or null when paused.</param>
/// <param name="Remaining">The frozen countdown when paused, or the remaining time at capture when running.</param>
/// <param name="PhaseLength">The full duration of the current phase.</param>
/// <param name="CompletedBreaks">The number of completed breaks.</param>
public sealed record TimerSnapshot(
    Phase Phase,
    bool IsPaused,
    DateTimeOffset? EndsAtUtc,
    TimeSpan Remaining,
    TimeSpan PhaseLength,
    int CompletedBreaks);
