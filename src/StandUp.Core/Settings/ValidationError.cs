namespace StandUp.Core.Settings;

/// <summary>Describes a validation error on a settings field.</summary>
public sealed record ValidationError(string Field, string Message);
