using Pbar6.Core.Problems;

namespace Pbar6.Tool.Repository;

public sealed record RepositoryFolder(string Path)
{
    private const string ScriptsFolderName = "scripts";
    private const string AllScriptsFile = "all.proj";
    private const string MarkerFile = "Pbar6.slnx";

    public string ScriptsPath => System.IO.Path.Combine(Path, ScriptsFolderName);

    public string AllScriptsProject => System.IO.Path.Combine(ScriptsPath, AllScriptsFile);

    public static RepositoryFolder Find(string start)
    {
        for (var folder = new DirectoryInfo(start); folder is not null; folder = folder.Parent)
            if (File.Exists(System.IO.Path.Combine(folder.FullName, MarkerFile))) return new RepositoryFolder(folder.FullName);
        throw new UserDecisionNeededException("Run this inside the pbar6 repository.");
    }
}
