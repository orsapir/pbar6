using Pbar6.Scripting.Variants;

namespace Pbar6.Tool.Repository;

public sealed record ScriptFolder(string Name, string Path)
{
    public string ProjectPath => System.IO.Path.Combine(Path, Name + ".csproj");

    public ScriptDescription? Description => ScriptDescription.Load(Path);

    public IEnumerable<string?> ListVariants() => (Description?.Variants?.Keys ?? []).Prepend(null);
}
