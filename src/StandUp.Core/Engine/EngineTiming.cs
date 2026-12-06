namespace StandUp.Core.Engine;

/// <summary>Defines the duration of the work and break phases.</summary>
public sealed record EngineTiming(TimeSpan Interval, TimeSpan Break);
