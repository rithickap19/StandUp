namespace StandUp.Core.Settings;

/// <summary>Reports the result of saving settings.</summary>
public sealed record SaveResult(bool Ok, AppSettings Settings, IReadOnlyList<ValidationError> Errors);
