using Pbar6.Core.Problems;

namespace Pbar6.Tool.Repository;

public sealed class ScriptCatalog(RepositoryFolder repository)
{
    public RepositoryFolder Repository => repository;

    public IReadOnlyList<ScriptFolder> FindAll() => Directory.GetDirectories(repository.ScriptsPath)
        .Select(path => new ScriptFolder(Path.GetFileName(path), path))
        .Where(script => File.Exists(script.ProjectPath))
        .OrderBy(script => script.Name, StringComparer.Ordinal)
        .ToList();

    public ScriptFolder Get(string name) => FindAll().FirstOrDefault(script => script.Name == name)
        ?? throw new UserDecisionNeededException($"There is no script '{name}'. Use 'pbar6 list' to see all of them, or 'pbar6 new {name}' to create it.");

    public ScriptFolder DescribeNew(string name)
    {
        var script = new ScriptFolder(name, Path.Combine(repository.ScriptsPath, name));
        return Directory.Exists(script.Path) ? throw new UserDecisionNeededException($"The folder scripts/{name} exists already.") : script;
    }
}
