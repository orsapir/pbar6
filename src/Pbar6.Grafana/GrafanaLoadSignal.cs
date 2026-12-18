using Pbar6.Core.Execution.Load;
using Pbar6.Core.Problems;

namespace Pbar6.Grafana;

public sealed class GrafanaLoadSignal(string name, GrafanaClient client, IReadOnlyList<PanelLimit> limits) : ILoadSignal
{
    private IReadOnlyList<GrafanaPanel>? panels;

    public string Name => name;

    public async Task<LoadLevel> Read(CancellationToken cancellation)
    {
        panels ??= await client.ReadPanels(cancellation);
        var levels = new List<LoadLevel>();
        foreach (var limit in limits) levels.Add(Judge(limit, await client.ReadNewestValue(FindPanel(limit.Panel), cancellation)));
        return levels.Contains(LoadLevel.Critical) ? LoadLevel.Critical
            : levels.Contains(LoadLevel.High) ? LoadLevel.High
            : levels.Contains(LoadLevel.Unknown) ? LoadLevel.Unknown
            : LoadLevel.Calm;
    }

    private GrafanaPanel FindPanel(string title) => panels!.FirstOrDefault(panel => string.Equals(panel.Title, title, StringComparison.OrdinalIgnoreCase))
        ?? throw new UserDecisionNeededException($"The dashboard of {name} has no panel '{title}'. It has: {string.Join(", ", panels!.Select(panel => panel.Title))}.");

    private static LoadLevel Judge(PanelLimit limit, double? value) => value switch
    {
        null => LoadLevel.Unknown,
        _ when value > limit.Stop => LoadLevel.Critical,
        _ when value > limit.SlowDown => LoadLevel.High,
        _ => LoadLevel.Calm,
    };
}
