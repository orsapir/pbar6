using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using Pbar6.Core.Problems;

namespace Pbar6.Tool.Repository.Programs;

public sealed class PublishedPrograms(RepositoryFolder repository) : IProgramSource
{
    private const string FolderName = "programs";

    public static bool ExistIn(RepositoryFolder repository) => Directory.Exists(FindFolder(repository));

    public Task Prepare(string projectPath) => File.Exists(FindProgram(projectPath))
        ? Task.CompletedTask
        : throw new UserDecisionNeededException($"{Path.GetFileNameWithoutExtension(projectPath)} is not part of this image.");

    public Task<T> Use<T>(string projectPath, Func<string, Task<T>> work) => work(FindProgram(projectPath));

    public string? FindVersion(string projectPath)
    {
        if (!File.Exists(FindProgram(projectPath))) return null;
        using var program = new PEReader(File.OpenRead(FindProgram(projectPath)));
        var metadata = program.GetMetadataReader();
        return metadata.GetGuid(metadata.GetModuleDefinition().Mvid).ToString("N");
    }

    private string FindProgram(string projectPath) => Path.Combine(FindFolder(repository), Path.GetFileNameWithoutExtension(projectPath) + ".dll");

    private static string FindFolder(RepositoryFolder repository) => Path.Combine(repository.Path, FolderName);
}
