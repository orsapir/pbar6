namespace Pbar6.Scripting.Configuration.Loading;

public sealed record LoadedSettings(PlatformSettings Settings, JsonObject Json, IReadOnlyList<SettingsLayer> Layers);
