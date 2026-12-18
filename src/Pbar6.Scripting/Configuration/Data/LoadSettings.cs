using System.ComponentModel;

namespace Pbar6.Scripting.Configuration.Data;

public sealed record LoadSettings
{
    [Description("Link to the Grafana dashboard, copied from the browser")]
    public required string Dashboard { get; init; }

    [Description("Panel names with the value above which runs get slower")]
    public IReadOnlyDictionary<string, double> SlowDown { get; init; } = new Dictionary<string, double>();

    [Description("Panel names with the value above which runs pause")]
    public IReadOnlyDictionary<string, double> Stop { get; init; } = new Dictionary<string, double>();
}
