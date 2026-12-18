using Pbar6.Scripting.Configuration.Loading;

namespace Pbar6.Tests.World.Helpers;

public sealed class SettingsFolder : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("pbar6-settings-").FullName;
    private readonly string before = Environment.CurrentDirectory;

    public SettingsFolder(string shared, string laptop)
    {
        Directory.CreateDirectory(Path.Combine(folder, "config", "places"));
        File.WriteAllText(Path.Combine(folder, "config", "shared.json"), shared);
        File.WriteAllText(Path.Combine(folder, "config", "places", "laptop.json"), laptop);
        Environment.CurrentDirectory = folder;
    }

    public LoadedSettings Load() => SettingsFiles.Load();

    public void Dispose()
    {
        Environment.CurrentDirectory = before;
        Directory.Delete(folder, true);
    }
}
