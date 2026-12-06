using System.Text.Json.Serialization;

namespace StandUp.Core.Settings;

/// <summary>Provides source-generated JSON metadata for persisted preferences.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = true)]
[JsonSerializable(typeof(AppSettings))]
[JsonSerializable(typeof(InstallSeed))]
public sealed partial class SettingsJsonContext : JsonSerializerContext;
