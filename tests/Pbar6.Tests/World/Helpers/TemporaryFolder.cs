namespace Pbar6.Tests.World.Helpers;

public sealed class TemporaryFolder : IDisposable
{
    public string Path { get; } = Directory.CreateTempSubdirectory("pbar6-files-").FullName;

    public void Write(string file, IEnumerable<string> lines) => File.WriteAllLines(System.IO.Path.Combine(Path, file), lines);

    public void Dispose() => Directory.Delete(Path, true);
}
