using System.ComponentModel;

namespace Pbar6.Scripting.Configuration.Data.Topics;

public sealed record MessageStoreSettings
{
    [Description("Name of the SQL data source that holds the table")]
    public required string DataSource { get; init; }

    [Description("The table. pbar6 creates it. It must not be a table of somebody else")]
    public required string Table { get; init; }

    [Description("Messages that are older than this many days are deleted from this table. Without it, nothing is ever deleted, and the table grows")]
    public int? KeepDays { get; init; }
}
