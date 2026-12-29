using Pbar6.Core.Execution.Safety;

namespace Pbar6.Web.Commands.Catalog;

public static class CommonInputs
{
    public const string FromIndices = "indices";
    public const string FromDataSources = "dataSources";
    public const string FromTopics = "topics";
    public const string FromDatasets = "datasets";
    public const string FromUser = "user";

    public static readonly CommandInput RunName = new("name", "Run", InputKind.Text) { Hint = "Leave it empty for the newest run" };

    public static readonly CommandInput OtherSources = new("use", "Use other data sources", InputKind.List) { IsRare = true, Hint = "One per line, such as orders-db=archive-db" };

    public static readonly CommandInput From = new("from", "From", InputKind.Time);

    public static readonly CommandInput Until = new("until", "Until", InputKind.Time);

    public static readonly CommandInput AcceptSize = new(RunSize.AcceptOption, "Start it, although it is large", InputKind.Switch) { IsRare = true };

    public static readonly CommandInput MayDelete = new(DeletePermission.Option, "Delete records that only this run added and that are gone at the source. Without this, it shows them and leaves them", InputKind.Switch) { IsRare = true };

    public static readonly CommandInput By = new("by", "Your name", InputKind.Text) { IsRequired = true, ChoicesFrom = FromUser };

    public static readonly CommandInput Group = new("group", "Group", InputKind.Text) { IsRequired = true, Hint = "The ID in brackets from the list of differences" };

    public static readonly CommandForm Fields = new("fields", "Compare fields", "Compares every field that the script reads or writes with the real tables and indices.", CommandEffect.Nothing,
        [new("list", "Only list the fields, and ask no database", InputKind.Switch), OtherSources]);
}
