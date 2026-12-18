using System.ComponentModel;

namespace Pbar6.Scripting.Configuration.Data;

public sealed record IndexSettings
{
    [Description("Name of the Elasticsearch data source")]
    public required string DataSource { get; init; }

    [Description("The alias behind which the readable indices are, such as read-orders")]
    public required string ReadAlias { get; init; }

    [Description("The field that holds the document ID. Needed when a script reads from the index")]
    public string? IdField { get; init; }

    [Description("True when the ID field is text and not a number")]
    public bool IdIsText { get; init; }

    [Description("Pattern of the real names, such as orders-{version}-{yyyy}-{mm}. Only {version} differs between an index and the one that replaces it")]
    public string? NamePattern { get; init; }

    [Description("For each schema version, the fields that have another name there. Scripts always use the old name")]
    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> RenamedFields { get; init; } = new Dictionary<string, IReadOnlyDictionary<string, string>>();

    [Description("While a reindex runs, every change is also written to the next index. Needs a name pattern")]
    public bool WriteBothDuringReindex { get; init; } = true;

    [Description("Refreshes the index before it is searched, so documents written a moment ago are found")]
    public bool RefreshBeforeSearch { get; init; }

    [Description("Index or alias for new records, when several indices are behind the read alias")]
    public string? IndexForNewRecords { get; init; }
}
