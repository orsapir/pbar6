using System.ComponentModel;

namespace Pbar6.Scripting.Configuration.Data.Topics;

public sealed record MessageStoreSettings
{
    [Description("Name of the SQL data source that holds the table")]
    public required string DataSource { get; init; }

    [Description("The table. pbar6 creates it. It must not be a table of somebody else")]
    public required string Table { get; init; }

    [Description("Messages are deleted after this many days")]
    public int KeepDays { get; init; } = 14;
}
