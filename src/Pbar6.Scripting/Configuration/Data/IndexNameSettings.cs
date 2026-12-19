using System.ComponentModel;

namespace Pbar6.Scripting.Configuration.Data;

public sealed record IndexNameSettings
{
    [Description("The name with {version}, {yyyy}, {mm}, {dd}, {quarter}, or any field of the document, such as orders-{version}-{country}-{yyyy}")]
    public required string Pattern { get; init; }

    [Description("This name is for documents of the last months, and the current month counts as one. Without it, the name is for all other documents")]
    public int? LastMonths { get; init; }
}
