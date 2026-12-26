using System.ComponentModel;

namespace Pbar6.Scripting.Configuration.Data;

public sealed record IndexNameSettings
{
    [Description("The name with {version}, {yyyy}, {mm}, {dd}, {quarter}, any field of the document, such as orders-{version}-{country}-{yyyy}, or a calculation from src/Pbar6.IndexNames, such as {size()}")]
    public required string Pattern { get; init; }

    [Description("This name is for documents of the last months, and the current month counts as one. Without it, the name is for all other documents")]
    public int? LastMonths { get; init; }

    [Description("The same in days, and today counts as one. For an index of each day, such as 90")]
    public int? LastDays { get; init; }
}
