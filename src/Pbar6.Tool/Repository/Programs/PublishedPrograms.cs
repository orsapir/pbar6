using Pbar6.Core.Problems;
using Pbar6.Scripting.Assembling;

namespace Pbar6.Tool.Repository.Programs;

public sealed class PublishedPrograms(RepositoryFolder repository) : IProgramSource
{
    private const string FolderName = "programs";

    public static bool ExistIn(RepositoryFolder repository) => Directory.Exists(FindFolder(repository));

    public Task Prepare(string projectPath) => File.Exists(FindProgram(projectPath))
        ? Task.CompletedTask
        : throw new UserDecisionNeededException($"{Path.GetFileNameWithoutExtension(projectPath)} is not part of this image.");

    public Task<T> Use<T>(string projectPath, Func<string, Task<T>> work) => work(FindProgram(projectPath));

    public string? FindVersion(string projectPath) => File.Exists(FindProgram(projectPath)) ? SourceFingerprint.Read(FindProgram(projectPath)) : null;

    private string FindProgram(string projectPath) => Path.Combine(FindFolder(repository), Path.GetFileNameWithoutExtension(projectPath) + ".dll");

    private static string FindFolder(RepositoryFolder repository) => Path.Combine(repository.Path, FolderName);
}
