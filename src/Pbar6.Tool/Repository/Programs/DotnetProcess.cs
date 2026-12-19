using System.Diagnostics;

namespace Pbar6.Tool.Repository.Programs;

public static class DotnetProcess
{
    private const string HostPathVariable = "DOTNET_HOST_PATH";

    public static ProcessStartInfo Describe(RepositoryFolder repository, IEnumerable<string> arguments) =>
        new(Environment.GetEnvironmentVariable(HostPathVariable) ?? "dotnet", arguments) { WorkingDirectory = repository.Path };
}
