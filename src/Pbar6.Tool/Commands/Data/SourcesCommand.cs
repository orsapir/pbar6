using Pbar6.Core.Problems;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Output;
using Pbar6.Scripting.Configuration.Loading;
using Pbar6.Scripting.DataSources;

namespace Pbar6.Tool.Commands.Data;

public sealed class SourcesCommand(LoadedSettings loaded, DataSourceCatalog dataSources, CommandArguments arguments, ICommandOutput output) : INamedCommand
{
    private static readonly TimeSpan LongestWait = TimeSpan.FromSeconds(15);

    public static string Name => "sources";

    public static string Description => "Connects to every data source and shows its version. Options: --types shows the types that can be used, --on PLACE";

    public async Task<int> Execute(CancellationToken cancellation)
    {
        if (arguments.Has("types")) return ShowTypes();
        output.Show($"Data sources in {string.Join(" and ", loaded.Layers.Select(layer => layer.File))}:");
        var results = await Task.WhenAll(loaded.Settings.DataSources.Select(source => Describe(source.Key, source.Value.Type, cancellation)));
        foreach (var result in results) output.Show(result.Line);
        return results.All(result => result.IsRight) ? ExitCode.Success : ExitCode.Problem;
    }

    private int ShowTypes()
    {
        foreach (var type in dataSources.Types) output.Show($"  {type.Name,-16} {type.Description}");
        return ExitCode.Success;
    }

    private async Task<(string Line, bool IsRight)> Describe(string name, string type, CancellationToken cancellation)
    {
        try
        {
            var server = await dataSources.Describe(name, cancellation).WaitAsync(LongestWait, cancellation);
            return ($"  {name,-16} {type,-14} {(server.IsSupported ? "works" : "TOO OLD"),-8} {server.Product} {server.Version}{(server.Advice is null ? "" : $"\n{"",-18}{server.Advice}")}", server.IsSupported);
        }
        catch (Exception problem) when (problem is not OperationCanceledException || !cancellation.IsCancellationRequested)
        {
            return ($"  {name,-16} {type,-14} {"NO",-8} {problem.Message}", false);
        }
    }
}
