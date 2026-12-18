using Pbar6.Core.Problems;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Output;
using Pbar6.Scripting.Configuration;
using Pbar6.Scripting.Connecting;

namespace Pbar6.Tool.Commands.Data;

public sealed class PanelsCommand(PlatformSettings settings, GrafanaConnector grafana, CommandArguments arguments, ICommandOutput output) : INamedCommand
{
    public static string Name => "panels";

    public static string Description => "Lists the Grafana panels of a data source with their values: pbar6 panels orders-db";

    public async Task<int> Execute(CancellationToken cancellation)
    {
        var name = arguments.RequireWord(0, "the name of a data source");
        var load = settings.FindDataSource(name).Load ?? throw new UserDecisionNeededException($"The data source '{name}' has no 'load' with a dashboard in the settings.");
        var client = grafana.Connect(load.Dashboard);
        foreach (var panel in await client.ReadPanels(cancellation)) output.Show($"  {panel.Title,-40} {await client.ReadNewestValue(panel, cancellation)}");
        return ExitCode.Success;
    }
}
