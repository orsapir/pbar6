using System.ComponentModel;

namespace Pbar6.Scripting.Configuration.Data;

public sealed record DatasetSettings
{
    [Description("Name of the data source with the table")]
    public required string DataSource { get; init; }

    [Description("Name of the table")]
    public required string Table { get; init; }

    [Description("Name of the index that holds the same records")]
    public string? Index { get; init; }
}
