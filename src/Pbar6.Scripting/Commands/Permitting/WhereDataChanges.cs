using Pbar6.Scripting.Configuration;
using Pbar6.Scripting.Configuration.Loading;

namespace Pbar6.Scripting.Commands.Permitting;

public static class WhereDataChanges
{
    private static readonly string[] TypesThatOnlyAnswer = ["api", "files"];

    public static IReadOnlyList<string> Describe(PlatformSettings settings, bool onlyOwnTables) => settings.DataSources
        .Where(source => onlyOwnTables ? source.Key == settings.TaskStorage : !source.Value.ReadOnly && !TypesThatOnlyAnswer.Contains(source.Value.Type))
        .Select(source => $"{source.Key} is {ServerAddress.TryRead(source.Value) ?? $"the login in {source.Value.SecretFile}"}")
        .ToList();
}
